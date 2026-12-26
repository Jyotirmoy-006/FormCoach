import {
  AxisRef,
  CalibratedBones,
  CORE_JOINTS,
  CoreJoint,
  PoseFrame,
  PoseId,
  PoseSide,
  Vec3,
} from './contract';

export const DEG_TO_RAD = Math.PI / 180;
export const RAD_TO_DEG = 180 / Math.PI;

export function v3(x: number, y: number, z: number): Vec3 {
  return { x, y, z };
}

export function add(a: Vec3, b: Vec3): Vec3 {
  return { x: a.x + b.x, y: a.y + b.y, z: a.z + b.z };
}

export function sub(a: Vec3, b: Vec3): Vec3 {
  return { x: a.x - b.x, y: a.y - b.y, z: a.z - b.z };
}

export function scale(a: Vec3, s: number): Vec3 {
  return { x: a.x * s, y: a.y * s, z: a.z * s };
}

export function dot(a: Vec3, b: Vec3): number {
  return a.x * b.x + a.y * b.y + a.z * b.z;
}

export function cross(a: Vec3, b: Vec3): Vec3 {
  return {
    x: a.y * b.z - a.z * b.y,
    y: a.z * b.x - a.x * b.z,
    z: a.x * b.y - a.y * b.x,
  };
}

export function len(a: Vec3): number {
  return Math.sqrt(a.x * a.x + a.y * a.y + a.z * a.z);
}

export function dist(a: Vec3, b: Vec3): number {
  return len(sub(a, b));
}

export function normalize(a: Vec3): Vec3 {
  const l = len(a);
  if (l < 1e-6) return { x: 0, y: 1, z: 0 };
  return { x: a.x / l, y: a.y / l, z: a.z / l };
}

export function clamp(val: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, val));
}

export function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

export function lerpVec3(a: Vec3, b: Vec3, t: number): Vec3 {
  return {
    x: lerp(a.x, b.x, t),
    y: lerp(a.y, b.y, t),
    z: lerp(a.z, b.z, t),
  };
}

export function midpoint(a: Vec3, b: Vec3): Vec3 {
  return { x: (a.x + b.x) * 0.5, y: (a.y + b.y) * 0.5, z: (a.z + b.z) * 0.5 };
}

/**
 * Interior joint angle at vertex B between vectors (A - B) and (C - B), in degrees [0..180].
 */
export function jointAngleDeg(a: Vec3, b: Vec3, c: Vec3): number {
  const ba = sub(a, b);
  const bc = sub(c, b);
  const lab = len(ba);
  const lcb = len(bc);
  if (lab < 1e-6 || lcb < 1e-6) return 180;
  const cos = clamp(dot(ba, bc) / (lab * lcb), -1, 1);
  return Math.acos(cos) * RAD_TO_DEG;
}

/**
 * Angle between segment (a -> b) and a world reference axis, folded to [0..90] or [0..180].
 */
export function axisTiltDeg(a: Vec3, b: Vec3, axis: AxisRef, fold90 = false): number {
  const dir = normalize(sub(b, a));
  let ref: Vec3;
  if (axis === 'vertical') ref = { x: 0, y: 1, z: 0 };
  else if (axis === 'horizontal') ref = { x: 1, y: 0, z: 0 };
  else ref = { x: 0, y: 0, z: 1 };

  const d = clamp(dot(dir, ref), -1, 1);
  const angle = Math.acos(fold90 ? Math.abs(d) : d) * RAD_TO_DEG;
  return angle;
}

/**
 * Signed medial knee valgus angle (positive = knee caving inward toward midline).
 */
export function computeKneeValgusDeg(hip: Vec3, knee: Vec3, ankle: Vec3, side: 'left' | 'right'): number {
  const idealX = lerp(hip.x, ankle.x, clamp((hip.y - knee.y) / Math.max(0.05, hip.y - ankle.y), 0, 1));
  const thighLen = Math.max(0.1, dist(hip, knee));
  // In standard +X right (user's left facing camera), inward for left knee (+X) is -X, inward for right knee (-X) is +X
  const deltaX = side === 'left' ? idealX - knee.x : knee.x - idealX;
  const approxAngle = Math.atan2(deltaX, thighLen * 0.65) * RAD_TO_DEG;
  return clamp(approxAngle, -25, 45);
}

/**
 * Default average adult human proportions (metres) used before calibration.
 */
export const DEFAULT_BONES: CalibratedBones = {
  shoulderWidth: 0.40,
  hipWidth: 0.24,
  torsoLength: 0.50,
  upperArm: 0.30,
  forearm: 0.26,
  thigh: 0.43,
  shin: 0.41,
  foot: 0.16,
  headOffset: 0.19,
  isCalibrated: false,
  sampleCount: 0,
};

/**
 * Human proportion clamps (metres) for 5-second standing calibration safety.
 */
export function clampBoneProportions(raw: Omit<CalibratedBones, 'isCalibrated' | 'sampleCount'>): Omit<CalibratedBones, 'isCalibrated' | 'sampleCount'> {
  return {
    shoulderWidth: clamp(raw.shoulderWidth, 0.28, 0.56),
    hipWidth: clamp(raw.hipWidth, 0.16, 0.38),
    torsoLength: clamp(raw.torsoLength, 0.36, 0.68),
    upperArm: clamp(raw.upperArm, 0.20, 0.42),
    forearm: clamp(raw.forearm, 0.18, 0.38),
    thigh: clamp(raw.thigh, 0.30, 0.58),
    shin: clamp(raw.shin, 0.28, 0.56),
    foot: clamp(raw.foot, 0.10, 0.24),
    headOffset: clamp(raw.headOffset, 0.13, 0.28),
  };
}

/**
 * Extracts raw segment bone lengths from a single standing pose frame.
 */
export function measureFrameBones(frame: PoseFrame): Omit<CalibratedBones, 'isCalibrated' | 'sampleCount'> {
  const j = frame.joints;
  const hipMid = midpoint(j.LeftHip.position, j.RightHip.position);
  const shMid = midpoint(j.LeftShoulder.position, j.RightShoulder.position);

  const upperArm =
    (dist(j.LeftShoulder.position, j.LeftElbow.position) +
      dist(j.RightShoulder.position, j.RightElbow.position)) *
    0.5;
  const forearm =
    (dist(j.LeftElbow.position, j.LeftWrist.position) +
      dist(j.RightElbow.position, j.RightWrist.position)) *
    0.5;
  const thigh =
    (dist(j.LeftHip.position, j.LeftKnee.position) +
      dist(j.RightHip.position, j.RightKnee.position)) *
    0.5;
  const shin =
    (dist(j.LeftKnee.position, j.LeftAnkle.position) +
      dist(j.RightKnee.position, j.RightAnkle.position)) *
    0.5;
  const foot =
    (dist(j.LeftAnkle.position, j.LeftFootIndex.position) +
      dist(j.RightAnkle.position, j.RightFootIndex.position)) *
    0.5;

  return {
    shoulderWidth: dist(j.LeftShoulder.position, j.RightShoulder.position),
    hipWidth: dist(j.LeftHip.position, j.RightHip.position),
    torsoLength: dist(hipMid, shMid),
    upperArm,
    forearm,
    thigh,
    shin,
    foot,
    headOffset: dist(shMid, j.Nose.position),
  };
}

export function averageBones(samples: PoseFrame[]): CalibratedBones {
  if (samples.length === 0) return { ...DEFAULT_BONES };

  const acc = {
    shoulderWidth: 0,
    hipWidth: 0,
    torsoLength: 0,
    upperArm: 0,
    forearm: 0,
    thigh: 0,
    shin: 0,
    foot: 0,
    headOffset: 0,
  };

  for (const s of samples) {
    const m = measureFrameBones(s);
    acc.shoulderWidth += m.shoulderWidth;
    acc.hipWidth += m.hipWidth;
    acc.torsoLength += m.torsoLength;
    acc.upperArm += m.upperArm;
    acc.forearm += m.forearm;
    acc.thigh += m.thigh;
    acc.shin += m.shin;
    acc.foot += m.foot;
    acc.headOffset += m.headOffset;
  }

  const n = samples.length;
  const clamped = clampBoneProportions({
    shoulderWidth: acc.shoulderWidth / n,
    hipWidth: acc.hipWidth / n,
    torsoLength: acc.torsoLength / n,
    upperArm: acc.upperArm / n,
    forearm: acc.forearm / n,
    thigh: acc.thigh / n,
    shin: acc.shin / n,
    foot: acc.foot / n,
    headOffset: acc.headOffset / n,
  });

  return {
    ...clamped,
    isCalibrated: true,
    sampleCount: n,
  };
}

/**
 * Forward-kinematics Personal Ghost builder:
 * Rebuilds the ideal reference pose using the user's OWN calibrated bone lengths,
 * with the ghost hips aligned directly to the user's live hips so separation = correction.
 *
 * Coordinate frame (world, user facing +Z toward mirror viewer):
 *   +X = user's left side (appears on right side from viewer, or mirrored in Spatial Mirror)
 *   +Y = up
 *   +Z = forward (direction user faces)
 */
export function buildPersonalGhost(
  pose: PoseId,
  bones: CalibratedBones,
  side: PoseSide,
  liveHipMid: Vec3,
  squatTargetDepth = 1.0,
): Record<CoreJoint, Vec3> {
  const halfHip = bones.hipWidth * 0.5;
  const halfSh = bones.shoulderWidth * 0.5;

  const joints = {} as Record<CoreJoint, Vec3>;

  if (pose === 'squat') {
    const d = clamp(squatTargetDepth, 0, 1);
    const kneeFlexDeg = lerp(0, 95, d); // ~85 deg interior knee angle at full depth
    const hipFlexDeg = lerp(0, 62, d);
    const torsoTiltDeg = lerp(2, 22, d); // ideal athletic upright chest

    const tRad = torsoTiltDeg * DEG_TO_RAD;
    const hRad = hipFlexDeg * DEG_TO_RAD;
    const shinBackRad = lerp(0, 16, d) * DEG_TO_RAD; // slight forward shin angle over toes
    const stanceHalf = halfHip + 0.05;

    // Anchor hips directly to user's hips
    const lHip = v3(halfHip, 0, 0);
    const rHip = v3(-halfHip, 0, 0);
    joints.LeftHip = lHip;
    joints.RightHip = rHip;

    // Torso leans slightly forward (+Z)
    const shMid = v3(0, Math.cos(tRad) * bones.torsoLength, Math.sin(tRad) * bones.torsoLength);
    joints.LeftShoulder = v3(halfSh, shMid.y, shMid.z);
    joints.RightShoulder = v3(-halfSh, shMid.y, shMid.z);
    joints.Nose = v3(
      0,
      shMid.y + Math.cos(tRad * 0.5) * bones.headOffset,
      shMid.z + Math.sin(tRad * 0.5) * bones.headOffset + 0.02,
    );

    // Arms counter-balance forward during squat
    const armElevRad = lerp(12, 82, d) * DEG_TO_RAD;
    const armSide = 0.04;
    for (const s of ['Left', 'Right'] as const) {
      const sign = s === 'Left' ? 1 : -1;
      const sh = joints[`${s}Shoulder`];
      const elbow = v3(
        sh.x + sign * armSide,
        sh.y - Math.cos(armElevRad) * bones.upperArm,
        sh.z + Math.sin(armElevRad) * bones.upperArm,
      );
      const wrist = v3(
        elbow.x,
        elbow.y - Math.cos(armElevRad + 0.06) * bones.forearm,
        elbow.z + Math.sin(armElevRad + 0.06) * bones.forearm,
      );
      joints[`${s}Elbow`] = elbow;
      joints[`${s}Wrist`] = wrist;
    }

    // Knees track cleanly over toes (no inward valgus)
    const kneeOutX = lerp(0, stanceHalf - halfHip + 0.04, d);
    const thighAngleFromDown = hRad + (kneeFlexDeg > 5 ? 0.05 : 0);
    for (const s of ['Left', 'Right'] as const) {
      const sign = s === 'Left' ? 1 : -1;
      const hip = joints[`${s}Hip`];
      const knee = v3(
        hip.x + sign * kneeOutX,
        hip.y - Math.cos(thighAngleFromDown) * bones.thigh,
        hip.z + Math.sin(thighAngleFromDown) * bones.thigh,
      );
      const ankle = v3(
        sign * stanceHalf,
        knee.y - Math.cos(shinBackRad) * bones.shin,
        knee.z - Math.sin(shinBackRad) * bones.shin,
      );
      joints[`${s}Knee`] = knee;
      joints[`${s}Ankle`] = ankle;
      joints[`${s}Heel`] = v3(ankle.x, ankle.y - 0.03, ankle.z - 0.05);
      joints[`${s}FootIndex`] = v3(ankle.x + sign * 0.03, ankle.y - 0.04, ankle.z + bones.foot * 0.85);
    }
  } else if (pose === 'warrior2') {
    const dir = side === 'left' ? 1 : -1; // +X is user's left
    // Upright level torso & pelvis
    joints.LeftHip = v3(halfHip, 0, 0);
    joints.RightHip = v3(-halfHip, 0, 0);
    joints.LeftShoulder = v3(halfSh, bones.torsoLength, 0);
    joints.RightShoulder = v3(-halfSh, bones.torsoLength, 0);
    // Head gazes toward front hand
    joints.Nose = v3(dir * 0.04, bones.torsoLength + bones.headOffset, 0.04);

    // Arms wide and strictly level (horizontal T)
    for (const s of ['Left', 'Right'] as const) {
      const sign = s === 'Left' ? 1 : -1;
      const sh = joints[`${s}Shoulder`];
      const elbow = v3(sh.x + sign * bones.upperArm, sh.y, 0);
      const wrist = v3(elbow.x + sign * bones.forearm, elbow.y, 0);
      joints[`${s}Elbow`] = elbow;
      joints[`${s}Wrist`] = wrist;
    }

    // Front leg bent ~90 deg, back leg straight & anchored
    const frontPrefix = dir === 1 ? 'Left' : 'Right';
    const backPrefix = dir === 1 ? 'Right' : 'Left';

    const frontHip = joints[`${frontPrefix}Hip`];
    const frontKnee = v3(frontHip.x + dir * bones.thigh * 0.96, frontHip.y - bones.thigh * 0.24, 0.04);
    const frontAnkle = v3(frontKnee.x + dir * 0.03, frontKnee.y - bones.shin * 0.98, 0.04);
    joints[`${frontPrefix}Knee`] = frontKnee;
    joints[`${frontPrefix}Ankle`] = frontAnkle;
    joints[`${frontPrefix}Heel`] = v3(frontAnkle.x - dir * 0.04, frontAnkle.y - 0.03, frontAnkle.z);
    joints[`${frontPrefix}FootIndex`] = v3(frontAnkle.x + dir * bones.foot * 0.85, frontAnkle.y - 0.04, frontAnkle.z);

    const backHip = joints[`${backPrefix}Hip`];
    const backThighAngle = 36 * DEG_TO_RAD;
    const backKnee = v3(
      backHip.x - dir * Math.sin(backThighAngle) * bones.thigh,
      backHip.y - Math.cos(backThighAngle) * bones.thigh,
      0,
    );
    const backAnkle = v3(
      backKnee.x - dir * Math.sin(backThighAngle) * bones.shin,
      backKnee.y - Math.cos(backThighAngle) * bones.shin,
      0,
    );
    joints[`${backPrefix}Knee`] = backKnee;
    joints[`${backPrefix}Ankle`] = backAnkle;
    joints[`${backPrefix}Heel`] = v3(backAnkle.x + dir * 0.04, backAnkle.y - 0.03, backAnkle.z - 0.04);
    joints[`${backPrefix}FootIndex`] = v3(backAnkle.x - dir * 0.03, backAnkle.y - 0.04, backAnkle.z + bones.foot * 0.72);
  } else {
    // Tree Pose: hips level, standing leg tall, raised knee turned out ~78 deg
    const dir = side === 'left' ? 1 : -1;
    const raisedPrefix = dir === 1 ? 'Left' : 'Right';
    const standingPrefix = dir === 1 ? 'Right' : 'Left';

    joints.LeftHip = v3(halfHip, 0, 0);
    joints.RightHip = v3(-halfHip, 0, 0);
    joints.LeftShoulder = v3(halfSh, bones.torsoLength, 0);
    joints.RightShoulder = v3(-halfSh, bones.torsoLength, 0);
    joints.Nose = v3(0, bones.torsoLength + bones.headOffset, 0.03);

    // Hands in prayer at heart center
    for (const s of ['Left', 'Right'] as const) {
      const sign = s === 'Left' ? 1 : -1;
      const sh = joints[`${s}Shoulder`];
      joints[`${s}Elbow`] = v3(sh.x + sign * 0.08, sh.y - bones.upperArm * 0.85, sh.z + 0.14);
      joints[`${s}Wrist`] = v3(sign * 0.03, sh.y - bones.upperArm * 0.45, sh.z + 0.28);
    }

    // Standing leg vertical
    const sHip = joints[`${standingPrefix}Hip`];
    const sKnee = v3(sHip.x, sHip.y - bones.thigh, 0);
    const sAnkle = v3(sKnee.x, sKnee.y - bones.shin, 0);
    joints[`${standingPrefix}Knee`] = sKnee;
    joints[`${standingPrefix}Ankle`] = sAnkle;
    joints[`${standingPrefix}Heel`] = v3(sAnkle.x, sAnkle.y - 0.03, sAnkle.z - 0.05);
    joints[`${standingPrefix}FootIndex`] = v3(sAnkle.x, sAnkle.y - 0.04, sAnkle.z + bones.foot * 0.85);

    // Raised leg turned out gracefully to inner thigh
    const rHip = joints[`${raisedPrefix}Hip`];
    const turnoutRad = 78 * DEG_TO_RAD;
    const kneeDrop = 0.22 * bones.thigh;
    const kneeOut = Math.sin(turnoutRad) * bones.thigh * 0.90;
    const kneeFwd = Math.cos(turnoutRad) * bones.thigh * 0.90;
    const rKnee = v3(rHip.x + dir * kneeOut, rHip.y - kneeDrop, kneeFwd);
    const rAnkle = v3(sHip.x + dir * 0.05, rHip.y - bones.thigh * 0.72, 0.02);
    joints[`${raisedPrefix}Knee`] = rKnee;
    joints[`${raisedPrefix}Ankle`] = rAnkle;
    joints[`${raisedPrefix}Heel`] = v3(rAnkle.x, rAnkle.y + 0.02, rAnkle.z);
    joints[`${raisedPrefix}FootIndex`] = v3(rAnkle.x + dir * 0.03, rAnkle.y - 0.10, rAnkle.z + 0.03);
  }

  // Shift ghost so its hip midpoint aligns identically to the user's live hip midpoint
  const ghostHipMid = midpoint(joints.LeftHip, joints.RightHip);
  const offset = sub(liveHipMid, ghostHipMid);
  for (const joint of CORE_JOINTS) {
    joints[joint] = add(joints[joint], offset);
  }

  return joints;
}

/**
 * Generates a realistic standing calibration PoseFrame for the 5-second calibration flow.
 */
export function buildStandingFrame(bones: CalibratedBones, timestampSeconds: number, hipY = 0.92): PoseFrame {
  const halfHip = bones.hipWidth * 0.5;
  const halfSh = bones.shoulderWidth * 0.5;
  const breathe = Math.sin(timestampSeconds * 2.1) * 0.004;
  const swayX = Math.sin(timestampSeconds * 0.9) * 0.008;

  const mk = (x: number, y: number, z: number, conf = 0.98) => ({
    position: v3(x + swayX, y, z),
    confidence: conf,
  });

  const shY = hipY + bones.torsoLength + breathe;

  return {
    timestampSeconds,
    isValid: true,
    source: 'simulator',
    joints: {
      Nose: mk(0, shY + bones.headOffset, 0.03),
      LeftShoulder: mk(halfSh, shY, 0),
      RightShoulder: mk(-halfSh, shY, 0),
      LeftElbow: mk(halfSh + 0.05, shY - bones.upperArm, 0.02),
      RightElbow: mk(-halfSh - 0.05, shY - bones.upperArm, 0.02),
      LeftWrist: mk(halfSh + 0.07, shY - bones.upperArm - bones.forearm, 0.04),
      RightWrist: mk(-halfSh - 0.07, shY - bones.upperArm - bones.forearm, 0.04),
      LeftHip: mk(halfHip, hipY, 0),
      RightHip: mk(-halfHip, hipY, 0),
      LeftKnee: mk(halfHip + 0.01, hipY - bones.thigh, 0),
      RightKnee: mk(-halfHip - 0.01, hipY - bones.thigh, 0),
      LeftAnkle: mk(halfHip + 0.02, hipY - bones.thigh - bones.shin, 0),
      RightAnkle: mk(-halfHip - 0.02, hipY - bones.thigh - bones.shin, 0),
      LeftHeel: mk(halfHip + 0.02, 0.03, -0.05),
      RightHeel: mk(-halfHip - 0.02, 0.03, -0.05),
      LeftFootIndex: mk(halfHip + 0.04, 0.02, bones.foot * 0.85),
      RightFootIndex: mk(-halfHip - 0.04, 0.02, bones.foot * 0.85),
    },
  };
}
