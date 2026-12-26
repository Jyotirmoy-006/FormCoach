import {
  CalibratedBones,
  CORE_JOINTS,
  CoreJoint,
  InputMode,
  JointEvaluation,
  JointStatus,
  MEDIAPIPE_TO_CORE,
  PoseEvaluation,
  PoseEvent,
  PoseFrame,
  PoseRuleSet,
  PoseSide,
  RuleCheck,
  SensorBridgeMessage,
  SquatPhase,
  WorstMomentSnapshot,
} from './contract';
import {
  axisTiltDeg,
  buildPersonalGhost,
  clamp,
  computeKneeValgusDeg,
  DEFAULT_BONES,
  jointAngleDeg,
  lerpVec3,
  midpoint,
  RAD_TO_DEG,
  sub,
} from './math';

interface DebounceState {
  candidate: JointStatus;
  since: number;
  committed: JointStatus;
}

/**
 * Converts a MediaPipe 33-landmark NDJSON message (from Recorded Clip or TCP 7777 Sensor Bridge)
 * into our pure 17-joint PoseFrame contract.
 */
export function mediaPipeMessageToPoseFrame(
  msg: SensorBridgeMessage,
  source: InputMode = 'clip',
): PoseFrame {
  const joints = {} as Record<CoreJoint, { position: { x: number; y: number; z: number }; confidence: number }>;
  for (const joint of CORE_JOINTS) {
    const idx = MEDIAPIPE_TO_CORE[joint];
    const p = msg.world[idx] ?? [0, 0, 0];
    const vis = msg.vis[idx] ?? 0;
    joints[joint] = {
      position: { x: p[0], y: p[1], z: p[2] },
      confidence: clamp(vis, 0, 1),
    };
  }
  return {
    timestampSeconds: msg.t,
    isValid: Boolean(msg.ok && msg.world.length >= 33 && msg.vis.length >= 33),
    joints,
    source,
  };
}

function mirrorJointName(j: CoreJoint, useLeft: boolean): CoreJoint {
  if (useLeft) {
    if (j.startsWith('Right')) return (`Left${j.slice(5)}`) as CoreJoint;
    return j;
  }
  if (j.startsWith('Left')) return (`Right${j.slice(4)}`) as CoreJoint;
  return j;
}

function resolveCheckJoints(check: RuleCheck, detectedSide: PoseSide): {
  joints: CoreJoint[];
  anchorJoint: CoreJoint;
} {
  if (!check.sideBound || check.sideBound === 'none' || detectedSide === 'none') {
    return { joints: check.joints, anchorJoint: check.anchorJoint };
  }
  const useLeft = check.sideBound === 'active' ? detectedSide === 'left' : detectedSide === 'right';
  return {
    joints: check.joints.map((j) => mirrorJointName(j, useLeft)),
    anchorJoint: mirrorJointName(check.anchorJoint, useLeft),
  };
}

export class PoseEngine {
  private smoothedFrame: PoseFrame | null = null;
  private debounceMap = new Map<string, DebounceState>();
  private previousStatuses = new Map<string, JointStatus>();
  private squatPhase: SquatPhase = 'standing';
  private repCount = 0;
  private minKneeInRep = 180;
  private worstInRepScore = 101;
  private worstInRepSnapshot: WorstMomentSnapshot | null = null;
  private globalWorstSnapshot: WorstMomentSnapshot | null = null;
  private bones: CalibratedBones = { ...DEFAULT_BONES };
  private smoothingAlpha: number;

  constructor(smoothingAlpha = 0.38) {
    this.smoothingAlpha = smoothingAlpha;
  }

  public setBones(bones: CalibratedBones): void {
    this.bones = { ...bones };
  }

  public getBones(): CalibratedBones {
    return this.bones;
  }

  public reset(): void {
    this.smoothedFrame = null;
    this.debounceMap.clear();
    this.previousStatuses.clear();
    this.squatPhase = 'standing';
    this.repCount = 0;
    this.minKneeInRep = 180;
    this.worstInRepScore = 101;
    this.worstInRepSnapshot = null;
    this.globalWorstSnapshot = null;
  }

  public resetWorstMoment(): void {
    this.globalWorstSnapshot = null;
    this.worstInRepSnapshot = null;
    this.worstInRepScore = 101;
  }

  /**
   * Auto-detects the active side for Warrior II (bent front knee) and Tree Pose (raised ankle).
   */
  public detectActiveSide(frame: PoseFrame, pose: PoseRuleSet['pose']): PoseSide {
    if (pose === 'squat') return 'none';
    const j = frame.joints;
    if (pose === 'warrior2') {
      const lAngle = jointAngleDeg(j.LeftHip.position, j.LeftKnee.position, j.LeftAnkle.position);
      const rAngle = jointAngleDeg(j.RightHip.position, j.RightKnee.position, j.RightAnkle.position);
      return lAngle < rAngle ? 'left' : 'right';
    }
    // Tree Pose: whichever ankle is higher off the floor
    return j.LeftAnkle.position.y > j.RightAnkle.position.y ? 'left' : 'right';
  }

  private smooth(frame: PoseFrame): PoseFrame {
    if (!this.smoothedFrame || frame.timestampSeconds < this.smoothedFrame.timestampSeconds) {
      this.smoothedFrame = {
        ...frame,
        joints: Object.fromEntries(
          CORE_JOINTS.map((k) => [k, { position: { ...frame.joints[k].position }, confidence: frame.joints[k].confidence }]),
        ) as PoseFrame['joints'],
      };
      return this.smoothedFrame;
    }

    const alpha = this.smoothingAlpha;
    const joints = {} as PoseFrame['joints'];
    for (const k of CORE_JOINTS) {
      const prev = this.smoothedFrame.joints[k];
      const curr = frame.joints[k];
      joints[k] = {
        position: lerpVec3(prev.position, curr.position, alpha),
        confidence: curr.confidence,
      };
    }
    this.smoothedFrame = {
      timestampSeconds: frame.timestampSeconds,
      isValid: frame.isValid,
      source: frame.source,
      joints,
    };
    return this.smoothedFrame;
  }

  private computeRawStatus(measured: number, min: number, max: number, margin: number): {
    status: JointStatus;
    deviation: number;
    isLow: boolean;
  } {
    if (measured >= min && measured <= max) {
      return { status: 'green', deviation: 0, isLow: false };
    }
    if (measured < min) {
      const dev = min - measured;
      return { status: dev <= margin ? 'yellow' : 'red', deviation: dev, isLow: true };
    }
    const dev = measured - max;
    return { status: dev <= margin ? 'yellow' : 'red', deviation: dev, isLow: false };
  }

  private applyDebounce(checkId: string, raw: JointStatus, t: number, holdSeconds: number): JointStatus {
    const existing = this.debounceMap.get(checkId);
    if (!existing) {
      this.debounceMap.set(checkId, { candidate: raw, since: t, committed: raw });
      return raw;
    }
    if (raw === existing.committed) {
      existing.candidate = raw;
      existing.since = t;
      return raw;
    }
    if (raw !== existing.candidate) {
      existing.candidate = raw;
      existing.since = t;
      return existing.committed;
    }
    if (t - existing.since >= holdSeconds) {
      existing.committed = raw;
      return raw;
    }
    return existing.committed;
  }

  private measureCheck(check: RuleCheck, frame: PoseFrame, joints: CoreJoint[], side: PoseSide): number {
    const j = frame.joints;
    switch (check.metric) {
      case 'joint_angle': {
        return jointAngleDeg(j[joints[0]].position, j[joints[1]].position, j[joints[2]].position);
      }
      case 'axis_tilt': {
        const a = joints[0];
        const b = joints[1];
        const pA =
          a.includes('Hip') ? midpoint(j.LeftHip.position, j.RightHip.position) : j[a].position;
        const pB =
          b.includes('Shoulder')
            ? midpoint(j.LeftShoulder.position, j.RightShoulder.position)
            : j[b].position;
        return axisTiltDeg(pA, pB, check.axis ?? 'vertical', true);
      }
      case 'knee_valgus': {
        const lV = computeKneeValgusDeg(j.LeftHip.position, j.LeftKnee.position, j.LeftAnkle.position, 'left');
        const rV = computeKneeValgusDeg(j.RightHip.position, j.RightKnee.position, j.RightAnkle.position, 'right');
        return Math.max(lV, rV);
      }
      case 'arm_level': {
        const d = sub(j.LeftWrist.position, j.RightWrist.position);
        const horiz = Math.max(0.01, Math.hypot(d.x, d.z));
        return Math.abs(Math.atan2(d.y, horiz) * RAD_TO_DEG);
      }
      case 'hip_level': {
        const d = sub(j.LeftHip.position, j.RightHip.position);
        const horiz = Math.max(0.01, Math.hypot(d.x, d.z));
        return Math.abs(Math.atan2(d.y, horiz) * RAD_TO_DEG);
      }
      case 'knee_turnout': {
        const hip = side === 'left' ? j.LeftHip.position : j.RightHip.position;
        const knee = side === 'left' ? j.LeftKnee.position : j.RightKnee.position;
        const dir = sub(knee, hip);
        const lateral = Math.abs(dir.x);
        const forward = Math.max(0.001, Math.abs(dir.z));
        return Math.atan2(lateral, forward) * RAD_TO_DEG;
      }
    }
  }

  public evaluate(rawFrame: PoseFrame, ruleSet: PoseRuleSet, disableSmoothing = false): PoseEvaluation {
    const frame = disableSmoothing ? rawFrame : this.smooth(rawFrame);
    const detectedSide = ruleSet.autoDetectSide ? this.detectActiveSide(frame, ruleSet.pose) : 'none';

    const jointStatuses = {} as Record<CoreJoint, JointStatus>;
    let lowConfidenceCount = 0;
    for (const k of CORE_JOINTS) {
      if (frame.joints[k].confidence < ruleSet.confidenceThreshold) {
        jointStatuses[k] = 'low_confidence';
        lowConfidenceCount++;
      } else {
        jointStatuses[k] = 'green';
      }
    }

    const evaluations: JointEvaluation[] = [];
    const events: PoseEvent[] = [];
    const t = frame.timestampSeconds;

    for (const check of ruleSet.checks) {
      const resolved = resolveCheckJoints(check, detectedSide);
      const hasLowConf = resolved.joints.some(
        (jk) => frame.joints[jk].confidence < ruleSet.confidenceThreshold,
      );
      const prevStatus = this.previousStatuses.get(check.id);

      if (hasLowConf) {
        const status = this.applyDebounce(check.id, 'low_confidence', t, 0.05);
        jointStatuses[resolved.anchorJoint] = 'low_confidence';
        if (status === 'low_confidence' && prevStatus !== 'low_confidence') {
          events.push({
            type: 'need_visibility',
            timestampSeconds: t,
            checkId: check.id,
            joint: resolved.anchorJoint,
            message: `Cannot see ${resolved.anchorJoint} clearly.`,
          });
        }
        this.previousStatuses.set(check.id, status);
        evaluations.push({
          checkId: check.id,
          label: check.label,
          anchorJoint: resolved.anchorJoint,
          joints: resolved.joints,
          measuredDeg: 0,
          targetMin: check.targetMin,
          targetMax: check.targetMax,
          margin: check.margin,
          rawStatus: 'low_confidence',
          status,
          priority: check.priority,
          deviationDeg: 0,
          tip: null,
          arrowDirection: null,
          side: detectedSide,
        });
        continue;
      }

      const measured = this.measureCheck(check, frame, resolved.joints, detectedSide);
      const { status: rawStatus, deviation, isLow } = this.computeRawStatus(
        measured,
        check.targetMin,
        check.targetMax,
        check.margin,
      );
      const status = this.applyDebounce(check.id, rawStatus, t, ruleSet.holdDebounceSeconds);

      if ((prevStatus === 'yellow' || prevStatus === 'red') && status === 'green') {
        events.push({
          type: 'check_fixed',
          timestampSeconds: t,
          checkId: check.id,
          joint: resolved.anchorJoint,
          message: `${check.label} fixed.`,
        });
      }
      this.previousStatuses.set(check.id, status);

      // Update anchor joint worst color (excluding low confidence handled above)
      const prevColor = jointStatuses[resolved.anchorJoint];
      if (
        status === 'red' ||
        (status === 'yellow' && prevColor !== 'red') ||
        (status === 'green' && prevColor === 'green')
      ) {
        jointStatuses[resolved.anchorJoint] = status;
      }

      // Mirror arrow X if side flipped to left
      const baseArrow = isLow ? check.arrowDirectionLow : check.arrowDirectionHigh;
      const arrow =
        status === 'green'
          ? null
          : {
              x: check.sideBound === 'active' && detectedSide === 'left' ? -baseArrow.x : baseArrow.x,
              y: baseArrow.y,
              z: baseArrow.z,
            };

      evaluations.push({
        checkId: check.id,
        label: check.label,
        anchorJoint: resolved.anchorJoint,
        joints: resolved.joints,
        measuredDeg: measured,
        targetMin: check.targetMin,
        targetMax: check.targetMax,
        margin: check.margin,
        rawStatus,
        status,
        priority: check.priority,
        deviationDeg: deviation,
        tip: status === 'green' ? null : isLow ? check.tipLow : check.tipHigh,
        arrowDirection: arrow,
        side: detectedSide,
      });
    }

    // Squat rep state machine (standing -> going_down -> bottom -> coming_up)
    const meanKneeAngle =
      (jointAngleDeg(
        frame.joints.LeftHip.position,
        frame.joints.LeftKnee.position,
        frame.joints.LeftAnkle.position,
      ) +
        jointAngleDeg(
          frame.joints.RightHip.position,
          frame.joints.RightKnee.position,
          frame.joints.RightAnkle.position,
        )) *
      0.5;

    let repJustCompleted = false;
    if (ruleSet.pose === 'squat') {
      if (this.squatPhase === 'standing') {
        if (meanKneeAngle < 155) {
          this.squatPhase = 'going_down';
          this.minKneeInRep = meanKneeAngle;
        }
      } else if (this.squatPhase === 'going_down') {
        if (meanKneeAngle < this.minKneeInRep) this.minKneeInRep = meanKneeAngle;
        if (meanKneeAngle <= 130) {
          this.squatPhase = 'bottom';
        } else if (meanKneeAngle > 162) {
          this.squatPhase = 'standing';
        }
      } else if (this.squatPhase === 'bottom') {
        if (meanKneeAngle < this.minKneeInRep) this.minKneeInRep = meanKneeAngle;
        if (meanKneeAngle > this.minKneeInRep + 16) {
          this.squatPhase = 'coming_up';
        }
      } else if (this.squatPhase === 'coming_up') {
        if (meanKneeAngle >= 158) {
          this.squatPhase = 'standing';
          this.repCount += 1;
          repJustCompleted = true;
          events.push({
            type: 'rep_completed',
            timestampSeconds: t,
            repCount: this.repCount,
            message: `Rep ${this.repCount} complete.`,
          });
        } else if (meanKneeAngle < this.minKneeInRep + 5) {
          this.squatPhase = 'bottom';
        }
      }
    }

    // Compute live score from evaluated (non-occluded) checks
    const judged = evaluations.filter((e) => e.status !== 'low_confidence');
    let score = 100;
    if (judged.length > 0) {
      let sum = 0;
      for (const e of judged) {
        if (e.status === 'green') sum += 100;
        else if (e.status === 'yellow') sum += Math.max(55, 85 - e.deviationDeg * 1.1);
        else sum += Math.max(15, 55 - e.deviationDeg * 1.4);
      }
      score = Math.round(sum / judged.length);
    }

    // Rank wrong joints by severity then priority ("one tip at a time")
    const actionable = evaluations
      .filter((e) => e.status === 'red' || e.status === 'yellow')
      .sort((a, b) => {
        if (a.status !== b.status) return a.status === 'red' ? -1 : 1;
        return a.priority - b.priority;
      });
    const activeTip =
      ruleSet.pose === 'squat' && this.squatPhase === 'standing'
        ? null
        : actionable[0] ?? null;

    // Build Personal Ghost aligned directly to user's hips
    const liveHipMid = midpoint(frame.joints.LeftHip.position, frame.joints.RightHip.position);
    const ghostDepth = ruleSet.pose === 'squat' ? clamp((175 - meanKneeAngle) / 88, 0.08, 1.0) : 1.0;
    const ghost = buildPersonalGhost(ruleSet.pose, this.bones, detectedSide, liveHipMid, ghostDepth);

    // Worst-moment capture for 3D replay
    let isWorstMomentUpdated = false;
    const inEvaluatedWindow =
      ruleSet.pose !== 'squat' || this.squatPhase === 'bottom' || this.squatPhase === 'going_down';

    if (inEvaluatedWindow && activeTip && score <= this.worstInRepScore) {
      this.worstInRepScore = score;
      this.worstInRepSnapshot = {
        frame: {
          ...frame,
          joints: Object.fromEntries(
            CORE_JOINTS.map((k) => [k, { position: { ...frame.joints[k].position }, confidence: frame.joints[k].confidence }]),
          ) as PoseFrame['joints'],
        },
        ghost: Object.fromEntries(CORE_JOINTS.map((k) => [k, { ...ghost[k] }])) as Record<CoreJoint, { x: number; y: number; z: number }>,
        score,
        timestampSeconds: t,
        side: detectedSide,
        evaluations: evaluations.map((e) => ({ ...e })),
        activeTip: { ...activeTip },
        repNumber: ruleSet.pose === 'squat' ? this.repCount + 1 : null,
      };
      if (!this.globalWorstSnapshot || score <= this.globalWorstSnapshot.score) {
        this.globalWorstSnapshot = this.worstInRepSnapshot;
        isWorstMomentUpdated = true;
      }
    }

    if (repJustCompleted) {
      this.worstInRepScore = 101;
      this.minKneeInRep = 180;
    }

    return {
      pose: ruleSet.pose,
      timestampSeconds: t,
      detectedSide,
      squatPhase: this.squatPhase,
      repCount: this.repCount,
      score,
      jointStatuses,
      evaluations,
      activeTip,
      ghost,
      events,
      worstMoment: this.globalWorstSnapshot,
      isWorstMomentUpdated,
      lowConfidenceCount,
    };
  }
}

/**
 * Teach Mode helper:
 * Synthesizes an explainable JSON rule file from 3 recorded "good rep" peak frames.
 */
export function synthesizeRuleFromGoodReps(
  baseRule: PoseRuleSet,
  repFrames: PoseFrame[],
): PoseRuleSet {
  const engine = new PoseEngine(1.0);
  const perCheck = new Map<string, number[]>();

  for (const frame of repFrames) {
    const evalRes = engine.evaluate(frame, baseRule, true);
    for (const chk of evalRes.evaluations) {
      if (chk.status === 'low_confidence') continue;
      const arr = perCheck.get(chk.checkId) ?? [];
      arr.push(chk.measuredDeg);
      perCheck.set(chk.checkId, arr);
    }
  }

  const nextChecks: RuleCheck[] = baseRule.checks.map((chk) => {
    const vals = perCheck.get(chk.id);
    if (!vals || vals.length === 0) return chk;
    const min = Math.min(...vals);
    const max = Math.max(...vals);
    const pad = Math.max(6, Math.round((max - min) * 0.45));
    return {
      ...chk,
      targetMin: Math.round(clamp(min - pad, -25, 175)),
      targetMax: Math.round(clamp(max + pad, -20, 180)),
      margin: Math.max(7, Math.round(pad * 1.4)),
    };
  });

  return {
    ...baseRule,
    description: `${baseRule.title} rules generated by Teach Mode from ${repFrames.length} good captures.`,
    checks: nextChecks,
  };
}
