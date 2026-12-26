import { DEFAULT_SIMULATOR_PARAMS } from './contract';
import { buildSimulatedPoseFrame } from './clips';
import { averageBones, axisTiltDeg, buildStandingFrame, clampBoneProportions, DEFAULT_BONES, jointAngleDeg, v3 } from './math';
import { PoseEngine } from './poseEngine';
import { DEFAULT_RULES, validateRuleSetJson } from './rules';

export interface UnitTestResult {
  id: string;
  name: string;
  category: string;
  passed: boolean;
  detail: string;
}

export function runPoseEngineUnitTests(): UnitTestResult[] {
  const results: UnitTestResult[] = [];

  const test = (id: string, category: string, name: string, fn: () => string) => {
    try {
      const detail = fn();
      results.push({ id, name, category, passed: true, detail });
    } catch (err) {
      results.push({ id, name, category, passed: false, detail: (err as Error).message });
    }
  };

  const assert = (cond: boolean, msg: string) => {
    if (!cond) throw new Error(msg);
  };

  test('angle_90', 'Math', 'Joint angle returns 90° for orthogonal vectors', () => {
    const deg = jointAngleDeg(v3(0, 1, 0), v3(0, 0, 0), v3(1, 0, 0));
    assert(Math.abs(deg - 90) < 0.01, `Expected 90°, got ${deg.toFixed(2)}°`);
    return `Measured ${deg.toFixed(2)}° (expected 90.00°)`;
  });

  test('axis_vertical', 'Math', 'Axis tilt check measures 30° forward torso lean', () => {
    const rad = (30 * Math.PI) / 180;
    const deg = axisTiltDeg(v3(0, 0, 0), v3(0, Math.cos(rad), Math.sin(rad)), 'vertical', true);
    assert(Math.abs(deg - 30) < 0.05, `Expected 30°, got ${deg.toFixed(2)}°`);
    return `Measured ${deg.toFixed(2)}° vs vertical axis`;
  });

  test('calib_clamp', 'Calibration', '5s bone calibration clamps outliers to human range', () => {
    const clamped = clampBoneProportions({
      ...DEFAULT_BONES,
      thigh: 1.9,
      shin: 0.05,
      shoulderWidth: 0.41,
    });
    assert(clamped.thigh === 0.58 && clamped.shin === 0.28, 'Clamping failed');
    const samples = [0, 0.5, 1.0, 1.5].map((t) => buildStandingFrame(DEFAULT_BONES, t));
    const avg = averageBones(samples);
    assert(avg.isCalibrated && avg.sampleCount === 4, 'Calibration lock failed');
    return `Clamped thigh=0.58m, shin=0.28m; locked ${avg.sampleCount} samples`;
  });

  test('low_conf', 'Visibility', 'Low-confidence joints are hidden instead of judged', () => {
    const engine = new PoseEngine(1.0);
    const frame = buildSimulatedPoseFrame('squat', {
      ...DEFAULT_SIMULATOR_PARAMS,
      squatDepth: 0.45,
      occludeLeftKnee: true,
    });
    const evalRes = engine.evaluate(frame, DEFAULT_RULES.squat, true);
    const kneeCheck = evalRes.evaluations.find((e) => e.checkId === 'squat_knee_depth');
    assert(kneeCheck?.status === 'low_confidence', `Expected low_confidence, got ${kneeCheck?.status}`);
    assert(evalRes.jointStatuses.LeftKnee === 'low_confidence', 'LeftKnee status should be hidden');
    return 'Occluded LeftKnee (conf 0.28 < 0.60) excluded from scoring';
  });

  test('debounce', 'Stability', 'Hold-time debounce prevents single-frame color flicker', () => {
    const engine = new PoseEngine(1.0);
    const good = buildSimulatedPoseFrame('warrior2', { ...DEFAULT_SIMULATOR_PARAMS, warriorKneeBend: 95 }, DEFAULT_BONES, 0.0);
    const bad = buildSimulatedPoseFrame('warrior2', { ...DEFAULT_SIMULATOR_PARAMS, warriorKneeBend: 145 }, DEFAULT_BONES, 0.06);
    const badHeld = buildSimulatedPoseFrame('warrior2', { ...DEFAULT_SIMULATOR_PARAMS, warriorKneeBend: 145 }, DEFAULT_BONES, 0.30);

    const r1 = engine.evaluate(good, DEFAULT_RULES.warrior2, true).evaluations.find((e) => e.checkId === 'warrior2_front_knee');
    const r2 = engine.evaluate(bad, DEFAULT_RULES.warrior2, true).evaluations.find((e) => e.checkId === 'warrior2_front_knee');
    const r3 = engine.evaluate(badHeld, DEFAULT_RULES.warrior2, true).evaluations.find((e) => e.checkId === 'warrior2_front_knee');

    assert(r1?.status === 'green', `r1 expected green, got ${r1?.status}`);
    assert(r2?.status === 'green', `r2 should stay debounced green at +60ms, got ${r2?.status}`);
    assert(r3?.status === 'red', `r3 should flip red after +240ms hold, got ${r3?.status}`);
    return 'Held green at 60ms spike; flipped red after 240ms sustained error';
  });

  test('squat_rep_machine', 'State Machine', 'Squat rep counter tracks standing -> going_down -> bottom -> coming_up', () => {
    const engine = new PoseEngine(1.0);
    const depths = [0, 0.35, 0.72, 0.96, 0.92, 0.65, 0.28, 0.0];
    let sawBottom = false;
    let finalReps = 0;
    depths.forEach((d, i) => {
      const f = buildSimulatedPoseFrame(
        'squat',
        { ...DEFAULT_SIMULATOR_PARAMS, squatDepth: d, squatTorsoLean: 8, squatKneeCave: 0 },
        DEFAULT_BONES,
        i * 0.4,
      );
      const r = engine.evaluate(f, DEFAULT_RULES.squat, true);
      if (r.squatPhase === 'bottom') sawBottom = true;
      finalReps = r.repCount;
    });
    assert(sawBottom && finalReps === 1, `sawBottom=${sawBottom}, reps=${finalReps}`);
    return `Completed full cycle and counted ${finalReps} rep`;
  });

  test('auto_side_yoga', 'Side Detection', 'Warrior II and Tree Pose auto-detect active left/right leg', () => {
    const engine = new PoseEngine(1.0);
    const wLeft = buildSimulatedPoseFrame('warrior2', { ...DEFAULT_SIMULATOR_PARAMS, warriorSide: 'left', warriorKneeBend: 92 });
    const wRight = buildSimulatedPoseFrame('warrior2', { ...DEFAULT_SIMULATOR_PARAMS, warriorSide: 'right', warriorKneeBend: 92 });
    const tLeft = buildSimulatedPoseFrame('tree', { ...DEFAULT_SIMULATOR_PARAMS, treeSide: 'left' });
    const tRight = buildSimulatedPoseFrame('tree', { ...DEFAULT_SIMULATOR_PARAMS, treeSide: 'right' });

    assert(engine.detectActiveSide(wLeft, 'warrior2') === 'left', 'Warrior II left failed');
    assert(engine.detectActiveSide(wRight, 'warrior2') === 'right', 'Warrior II right failed');
    assert(engine.detectActiveSide(tLeft, 'tree') === 'left', 'Tree left failed');
    assert(engine.detectActiveSide(tRight, 'tree') === 'right', 'Tree right failed');
    return 'Detected Warrior II (L/R) and Tree Pose (L/R) accurately';
  });

  test('ghost_pose_calibrated', 'Personal Ghost', 'Ghost pose uses calibrated bones and aligns to live hips', () => {
    const engine = new PoseEngine(1.0);
    engine.setBones({ ...DEFAULT_BONES, torsoLength: 0.60, thigh: 0.50, isCalibrated: true });
    const frame = buildSimulatedPoseFrame('squat', { ...DEFAULT_SIMULATOR_PARAMS, squatDepth: 0.8 }, DEFAULT_BONES, 0.2);
    const res = engine.evaluate(frame, DEFAULT_RULES.squat, true);

    const liveMidY = (frame.joints.LeftHip.position.y + frame.joints.RightHip.position.y) * 0.5;
    const ghostMidY = (res.ghost.LeftHip.y + res.ghost.RightHip.y) * 0.5;
    assert(Math.abs(liveMidY - ghostMidY) < 0.001, 'Ghost hip midpoint drifted from live hips');

    const shY = (res.ghost.LeftShoulder.y + res.ghost.RightShoulder.y) * 0.5;
    const shZ = (res.ghost.LeftShoulder.z + res.ghost.RightShoulder.z) * 0.5;
    const hipZ = (res.ghost.LeftHip.z + res.ghost.RightHip.z) * 0.5;
    const torso = Math.hypot(shY - ghostMidY, shZ - hipZ);
    assert(Math.abs(torso - 0.60) < 0.015, `Expected torso ~0.60m, got ${torso.toFixed(3)}m`);
    return `Aligned to live hips (Δ=${Math.abs(liveMidY - ghostMidY).toFixed(4)}m), torso=${torso.toFixed(2)}m`;
  });

  test('pose_events', 'Events', 'Emits RepCompleted, CheckFixed, and NeedVisibility events', () => {
    const engine = new PoseEngine(1.0);
    // NeedVisibility
    const occ = buildSimulatedPoseFrame('squat', { ...DEFAULT_SIMULATOR_PARAMS, occludeLeftKnee: true }, DEFAULT_BONES, 0.0);
    const eOcc = engine.evaluate(occ, DEFAULT_RULES.squat, true);
    assert(eOcc.events.some((e) => e.type === 'need_visibility'), 'Missing need_visibility event');

    // CheckFixed
    const wEngine = new PoseEngine(1.0);
    wEngine.evaluate(buildSimulatedPoseFrame('warrior2', { ...DEFAULT_SIMULATOR_PARAMS, warriorKneeBend: 148 }, DEFAULT_BONES, 0.0), DEFAULT_RULES.warrior2, true);
    wEngine.evaluate(buildSimulatedPoseFrame('warrior2', { ...DEFAULT_SIMULATOR_PARAMS, warriorKneeBend: 95 }, DEFAULT_BONES, 0.05), DEFAULT_RULES.warrior2, true);
    const fixed = wEngine.evaluate(buildSimulatedPoseFrame('warrior2', { ...DEFAULT_SIMULATOR_PARAMS, warriorKneeBend: 95 }, DEFAULT_BONES, 0.30), DEFAULT_RULES.warrior2, true);
    assert(fixed.events.some((e) => e.type === 'check_fixed'), 'Missing check_fixed event');

    // RepCompleted
    const sEngine = new PoseEngine(1.0);
    const depths = [0, 0.35, 0.72, 0.96, 0.92, 0.65, 0.28, 0.0];
    let sawRep = false;
    depths.forEach((d, i) => {
      const r = sEngine.evaluate(buildSimulatedPoseFrame('squat', { ...DEFAULT_SIMULATOR_PARAMS, squatDepth: d, squatTorsoLean: 8 }, DEFAULT_BONES, i * 0.4), DEFAULT_RULES.squat, true);
      if (r.events.some((e) => e.type === 'rep_completed')) sawRep = true;
    });
    assert(sawRep, 'Missing rep_completed event');
    return 'Fired need_visibility, check_fixed, and rep_completed events';
  });

  test('rule_validator', 'Schema', 'JSON rule validator accepts valid rules and rejects broken ranges', () => {
    const ok = validateRuleSetJson(JSON.stringify(DEFAULT_RULES.squat));
    assert(ok.valid, 'Valid squat rule rejected');
    const broken = JSON.parse(JSON.stringify(DEFAULT_RULES.squat));
    broken.checks[0].targetMin = 140;
    broken.checks[0].targetMax = 80;
    const bad = validateRuleSetJson(JSON.stringify(broken));
    assert(!bad.valid, 'Invalid target range was accepted');
    return 'Accepted squat.json v1; rejected targetMin > targetMax';
  });

  return results;
}
