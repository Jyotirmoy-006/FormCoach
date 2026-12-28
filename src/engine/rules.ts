import { CORE_JOINTS, PoseId, PoseRuleSet, RuleCheck } from './contract';

export const DEFAULT_RULES: Record<PoseId, PoseRuleSet> = {
  squat: {
    version: 1,
    pose: 'squat',
    title: 'Squat',
    type: 'dynamic',
    cameraView: 'side',
    autoDetectSide: false,
    confidenceThreshold: 0.6,
    holdDebounceSeconds: 0.16,
    description: 'Dynamic rep check evaluated at the bottom of the squat. Side view highlights depth and torso lean.',
    checks: [
      {
        id: 'squat_knee_depth',
        label: 'Squat Depth (Knee Angle)',
        metric: 'joint_angle',
        joints: ['LeftHip', 'LeftKnee', 'LeftAnkle'],
        anchorJoint: 'LeftKnee',
        sideBound: 'none',
        targetMin: 72,
        targetMax: 105,
        margin: 18,
        priority: 1,
        tipLow: 'Squat is deeper than needed — control the rebound slightly higher.',
        tipHigh: 'Drop your hips lower until your thighs reach parallel.',
        arrowDirectionLow: { x: 0, y: 1, z: 0 },
        arrowDirectionHigh: { x: 0, y: -1, z: 0 },
      },
      {
        id: 'squat_torso_lean',
        label: 'Chest & Torso Lean',
        metric: 'axis_tilt',
        joints: ['LeftHip', 'LeftShoulder'],
        anchorJoint: 'LeftShoulder',
        axis: 'vertical',
        sideBound: 'none',
        targetMin: 8,
        targetMax: 34,
        margin: 14,
        priority: 2,
        tipLow: 'Let your hips sit back slightly to keep balance over midfoot.',
        tipHigh: 'Lift your chest — your torso is falling too far forward.',
        arrowDirectionLow: { x: 0, y: 0, z: 1 },
        arrowDirectionHigh: { x: 0, y: 0.85, z: -0.5 },
      },
      {
        id: 'squat_knee_valgus',
        label: 'Knee Tracking (Valgus)',
        metric: 'knee_valgus',
        joints: ['LeftHip', 'LeftKnee', 'LeftAnkle'],
        anchorJoint: 'LeftKnee',
        sideBound: 'none',
        targetMin: -8,
        targetMax: 8,
        margin: 8,
        priority: 3,
        tipLow: 'Let your knees track naturally in line with your toes.',
        tipHigh: 'Drive your knees outward over your toes instead of caving in.',
        arrowDirectionLow: { x: -1, y: 0, z: 0 },
        arrowDirectionHigh: { x: 1, y: 0, z: 0 },
      },
    ],
  },
  warrior2: {
    version: 1,
    pose: 'warrior2',
    title: 'Warrior II',
    type: 'static',
    cameraView: 'front',
    autoDetectSide: true,
    confidenceThreshold: 0.6,
    holdDebounceSeconds: 0.18,
    description: 'Static standing hold that auto-detects the front bent leg and tracks knee bend, level arms, and upright spine.',
    checks: [
      {
        id: 'warrior2_front_knee',
        label: 'Front Knee Bend',
        metric: 'joint_angle',
        joints: ['RightHip', 'RightKnee', 'RightAnkle'],
        anchorJoint: 'RightKnee',
        sideBound: 'active',
        targetMin: 82,
        targetMax: 108,
        margin: 18,
        priority: 1,
        tipLow: 'Ease slightly out of the lunge so the knee stays stacked over your ankle.',
        tipHigh: 'Bend your front knee deeper toward a 90° right angle.',
        arrowDirectionLow: { x: 0, y: 1, z: 0 },
        arrowDirectionHigh: { x: 0, y: -1, z: 0 },
      },
      {
        id: 'warrior2_arms_level',
        label: 'Arms Level',
        metric: 'arm_level',
        joints: ['LeftWrist', 'RightWrist'],
        anchorJoint: 'RightWrist',
        axis: 'horizontal',
        sideBound: 'none',
        targetMin: 0,
        targetMax: 7,
        margin: 7,
        priority: 2,
        tipLow: 'Keep both wrists floating along the same shoulder line.',
        tipHigh: 'Level your arms straight out to shoulder height.',
        arrowDirectionLow: { x: 0, y: 1, z: 0 },
        arrowDirectionHigh: { x: 0, y: 1, z: 0 },
      },
      {
        id: 'warrior2_torso_vertical',
        label: 'Torso Vertical',
        metric: 'axis_tilt',
        joints: ['RightHip', 'RightShoulder'],
        anchorJoint: 'RightShoulder',
        axis: 'vertical',
        sideBound: 'none',
        targetMin: 0,
        targetMax: 9,
        margin: 8,
        priority: 3,
        tipLow: 'Stack shoulders directly above your hips.',
        tipHigh: 'Draw your torso upright instead of leaning toward your front leg.',
        arrowDirectionLow: { x: 0, y: 1, z: 0 },
        arrowDirectionHigh: { x: 1, y: 0.3, z: 0 },
      },
    ],
  },
  tree: {
    version: 1,
    pose: 'tree',
    title: 'Tree Pose',
    type: 'static',
    cameraView: 'front',
    autoDetectSide: true,
    confidenceThreshold: 0.6,
    holdDebounceSeconds: 0.18,
    description: 'Static balance hold that auto-detects the raised leg and tracks level hips, knee turnout, and upright torso.',
    checks: [
      {
        id: 'tree_hips_level',
        label: 'Hips Level',
        metric: 'hip_level',
        joints: ['LeftHip', 'RightHip'],
        anchorJoint: 'RightHip',
        axis: 'horizontal',
        sideBound: 'none',
        targetMin: 0,
        targetMax: 7,
        margin: 6,
        priority: 1,
        tipLow: 'Keep both hip points balanced level across the midline.',
        tipHigh: 'Tuck your standing hip inward so your pelvis stays level.',
        arrowDirectionLow: { x: 0, y: -1, z: 0 },
        arrowDirectionHigh: { x: 0, y: -1, z: 0 },
      },
      {
        id: 'tree_knee_turnout',
        label: 'Raised Knee Turnout',
        metric: 'knee_turnout',
        joints: ['RightHip', 'RightKnee'],
        anchorJoint: 'RightKnee',
        sideBound: 'active',
        targetMin: 60,
        targetMax: 90,
        margin: 18,
        priority: 2,
        tipLow: 'Open your raised knee farther out to the side.',
        tipHigh: 'Relax the raised knee so your hips stay facing forward.',
        arrowDirectionLow: { x: -1, y: 0, z: -0.3 },
        arrowDirectionHigh: { x: 0, y: 0, z: 1 },
      },
      {
        id: 'tree_torso_lean',
        label: 'Torso Balance',
        metric: 'axis_tilt',
        joints: ['RightHip', 'RightShoulder'],
        anchorJoint: 'RightShoulder',
        axis: 'vertical',
        sideBound: 'none',
        targetMin: 0,
        targetMax: 8,
        margin: 7,
        priority: 3,
        tipLow: 'Grow tall through the crown of your head.',
        tipHigh: 'Center your ribcage directly above your standing foot.',
        arrowDirectionLow: { x: 0, y: 1, z: 0 },
        arrowDirectionHigh: { x: 1, y: 0.3, z: 0 },
      },
    ],
  },
};

export interface RuleValidationResult {
  valid: boolean;
  ruleSet?: PoseRuleSet;
  error?: string;
}

const VALID_JOINTS = new Set<string>(CORE_JOINTS);
const VALID_METRICS = new Set(['joint_angle', 'axis_tilt', 'knee_valgus', 'arm_level', 'hip_level', 'knee_turnout']);

export function validateRuleSetJson(rawJson: string): RuleValidationResult {
  let parsed: unknown;
  try {
    parsed = JSON.parse(rawJson);
  } catch (err) {
    return { valid: false, error: `Invalid JSON syntax: ${(err as Error).message}` };
  }

  if (!parsed || typeof parsed !== 'object') {
    return { valid: false, error: 'Rule file must be a JSON object.' };
  }

  const obj = parsed as Partial<PoseRuleSet>;
  if (obj.version !== 1) return { valid: false, error: 'version must equal 1.' };
  if (obj.pose !== 'squat' && obj.pose !== 'warrior2' && obj.pose !== 'tree') {
    return { valid: false, error: 'pose must be "squat", "warrior2", or "tree".' };
  }
  if (!Array.isArray(obj.checks) || obj.checks.length === 0) {
    return { valid: false, error: 'checks must be a non-empty array.' };
  }

  for (const chk of obj.checks as Partial<RuleCheck>[]) {
    if (!chk.id || !chk.label) return { valid: false, error: 'Each check requires id and label.' };
    if (!chk.metric || !VALID_METRICS.has(chk.metric)) {
      return { valid: false, error: `Unsupported metric "${chk.metric}" in check "${chk.id}".` };
    }
    if (!chk.anchorJoint || !VALID_JOINTS.has(chk.anchorJoint)) {
      return { valid: false, error: `Unknown anchorJoint "${chk.anchorJoint}" in check "${chk.id}".` };
    }
    if (!Array.isArray(chk.joints) || chk.joints.some((j) => !VALID_JOINTS.has(j))) {
      return { valid: false, error: `Invalid joints list in check "${chk.id}".` };
    }
    if (
      typeof chk.targetMin !== 'number' ||
      typeof chk.targetMax !== 'number' ||
      typeof chk.margin !== 'number' ||
      chk.targetMin > chk.targetMax
    ) {
      return { valid: false, error: `targetMin/targetMax/margin invalid in check "${chk.id}".` };
    }
  }

  return { valid: true, ruleSet: parsed as PoseRuleSet };
}

export function cloneRuleSet(rule: PoseRuleSet): PoseRuleSet {
  return JSON.parse(JSON.stringify(rule)) as PoseRuleSet;
}
