export type PoseId = 'squat' | 'warrior2' | 'tree';

export type InputMode = 'clip' | 'simulator' | 'bridge';

export type AppView = 'mirror' | 'replay' | 'rules' | 'contract';

export type CameraView = 'side' | 'front';

export type PoseSide = 'none' | 'left' | 'right';

export type JointStatus = 'green' | 'yellow' | 'red' | 'low_confidence';

export type SquatPhase = 'standing' | 'going_down' | 'bottom' | 'coming_up';

export interface Vec3 {
  x: number;
  y: number;
  z: number;
}

export const CORE_JOINTS = [
  'Nose',
  'LeftShoulder',
  'RightShoulder',
  'LeftElbow',
  'RightElbow',
  'LeftWrist',
  'RightWrist',
  'LeftHip',
  'RightHip',
  'LeftKnee',
  'RightKnee',
  'LeftAnkle',
  'RightAnkle',
  'LeftHeel',
  'RightHeel',
  'LeftFootIndex',
  'RightFootIndex',
] as const;

export type CoreJoint = (typeof CORE_JOINTS)[number];

/** MediaPipe Pose Landmarker (33 landmarks) -> 17 Core Joints */
export const MEDIAPIPE_TO_CORE: Record<CoreJoint, number> = {
  Nose: 0,
  LeftShoulder: 11,
  RightShoulder: 12,
  LeftElbow: 13,
  RightElbow: 14,
  LeftWrist: 15,
  RightWrist: 16,
  LeftHip: 23,
  RightHip: 24,
  LeftKnee: 25,
  RightKnee: 26,
  LeftAnkle: 27,
  RightAnkle: 28,
  LeftHeel: 29,
  RightHeel: 30,
  LeftFootIndex: 31,
  RightFootIndex: 32,
};

export const BONE_CONNECTIONS: ReadonlyArray<[CoreJoint, CoreJoint]> = [
  ['LeftShoulder', 'RightShoulder'],
  ['LeftShoulder', 'LeftElbow'],
  ['LeftElbow', 'LeftWrist'],
  ['RightShoulder', 'RightElbow'],
  ['RightElbow', 'RightWrist'],
  ['LeftShoulder', 'LeftHip'],
  ['RightShoulder', 'RightHip'],
  ['LeftHip', 'RightHip'],
  ['LeftHip', 'LeftKnee'],
  ['LeftKnee', 'LeftAnkle'],
  ['LeftAnkle', 'LeftHeel'],
  ['LeftAnkle', 'LeftFootIndex'],
  ['LeftHeel', 'LeftFootIndex'],
  ['RightHip', 'RightKnee'],
  ['RightKnee', 'RightAnkle'],
  ['RightAnkle', 'RightHeel'],
  ['RightAnkle', 'RightFootIndex'],
  ['RightHeel', 'RightFootIndex'],
];

export interface JointSample {
  position: Vec3;
  confidence: number;
}

/** Pure PoseFrame contract shared across Pose Engine and 3D Spatial Mirror */
export interface PoseFrame {
  timestampSeconds: number;
  isValid: boolean;
  joints: Record<CoreJoint, JointSample>;
  source: InputMode;
}

/** NDJSON message streamed over TCP port 7777 by recorder/bridge_test.py */
export interface SensorBridgeMessage {
  t: number;
  ok: boolean;
  world: [number, number, number][]; // 33 hip-centred metres
  vis: number[]; // 33 confidence scores [0..1]
}

/** Recorded Clip JSON schema v1 */
export interface RecordedClip {
  version: 1;
  source: string;
  pose: PoseId;
  label: string;
  displayName: string;
  description: string;
  side: PoseSide;
  view: CameraView;
  fps: number;
  joints: string[];
  frames: SensorBridgeMessage[];
}

export type MetricType =
  | 'joint_angle' // angle at vertex B between BA and BC
  | 'axis_tilt' // angle between segment (A -> B) and reference axis
  | 'knee_valgus' // inward medial knee collapse relative to hip-ankle plane
  | 'arm_level' // tilt of wrist-to-wrist line vs horizontal
  | 'hip_level' // tilt of hip-to-hip line vs horizontal
  | 'knee_turnout'; // outward angle of raised knee relative to frontal plane

export type AxisRef = 'vertical' | 'horizontal' | 'forward';

export interface RuleCheck {
  id: string;
  label: string;
  metric: MetricType;
  /** Used when metric is joint_angle ([A, B_vertex, C]) or axis_tilt ([A, B]) */
  joints: CoreJoint[];
  /** Primary joint where colored ring, arc, and floating arrow anchor */
  anchorJoint: CoreJoint;
  axis?: AxisRef;
  /** Supports side-aware mirroring for Warrior II / Tree */
  sideBound?: 'active' | 'opposite' | 'none';
  targetMin: number;
  targetMax: number;
  margin: number;
  /** Lower number = higher priority for "one tip at a time" */
  priority: number;
  tipLow: string;
  tipHigh: string;
  arrowDirectionLow: Vec3;
  arrowDirectionHigh: Vec3;
}

export interface PoseRuleSet {
  version: 1;
  pose: PoseId;
  title: string;
  type: 'dynamic' | 'static';
  cameraView: CameraView;
  autoDetectSide: boolean;
  confidenceThreshold: number;
  holdDebounceSeconds: number;
  description: string;
  checks: RuleCheck[];
}

export interface CalibratedBones {
  shoulderWidth: number;
  hipWidth: number;
  torsoLength: number;
  upperArm: number;
  forearm: number;
  thigh: number;
  shin: number;
  foot: number;
  headOffset: number;
  isCalibrated: boolean;
  sampleCount: number;
}

export interface JointEvaluation {
  checkId: string;
  label: string;
  anchorJoint: CoreJoint;
  joints: CoreJoint[];
  measuredDeg: number;
  targetMin: number;
  targetMax: number;
  margin: number;
  rawStatus: JointStatus;
  status: JointStatus; // debounced
  priority: number;
  deviationDeg: number;
  tip: string | null;
  arrowDirection: Vec3 | null;
  side: PoseSide;
}

export interface WorstMomentSnapshot {
  frame: PoseFrame;
  ghost: Record<CoreJoint, Vec3>;
  score: number;
  timestampSeconds: number;
  side: PoseSide;
  evaluations: JointEvaluation[];
  activeTip: JointEvaluation | null;
  repNumber: number | null;
}

export type PoseEventType = 'rep_completed' | 'check_fixed' | 'need_visibility';

export interface PoseEvent {
  type: PoseEventType;
  timestampSeconds: number;
  checkId?: string;
  joint?: CoreJoint;
  repCount?: number;
  score?: number;
  message: string;
}

export interface PoseEvaluation {
  pose: PoseId;
  timestampSeconds: number;
  detectedSide: PoseSide;
  squatPhase: SquatPhase;
  repCount: number;
  score: number; // 0..100 computed strictly from evaluated high-confidence checks
  jointStatuses: Record<CoreJoint, JointStatus>;
  evaluations: JointEvaluation[];
  activeTip: JointEvaluation | null;
  ghost: Record<CoreJoint, Vec3>;
  events: PoseEvent[];
  worstMoment: WorstMomentSnapshot | null;
  isWorstMomentUpdated: boolean;
  lowConfidenceCount: number;
}

export interface SimulatorParams {
  // Squat
  squatDepth: number; // 0 = standing, 1 = deep
  squatTorsoLean: number; // degrees extra forward lean
  squatKneeCave: number; // degrees inward valgus
  // Warrior II
  warriorSide: 'left' | 'right';
  warriorKneeBend: number; // target ~90 deg knee flexion
  warriorArmTilt: number; // degrees off horizontal
  warriorTorsoLean: number; // degrees lean toward front leg
  // Tree
  treeSide: 'left' | 'right';
  treeHipTilt: number; // degrees tilt
  treeKneeTurnout: number; // degrees turnout (target ~65-88)
  treeTorsoLean: number; // degrees lean
  // Visibility simulation
  occludeLeftKnee: boolean;
  occludeRightWrist: boolean;
}

export const DEFAULT_SIMULATOR_PARAMS: SimulatorParams = {
  squatDepth: 0.78,
  squatTorsoLean: 18,
  squatKneeCave: 4,
  warriorSide: 'right',
  warriorKneeBend: 96,
  warriorArmTilt: 2,
  warriorTorsoLean: 4,
  treeSide: 'right',
  treeHipTilt: 3,
  treeKneeTurnout: 74,
  treeTorsoLean: 2,
  occludeLeftKnee: false,
  occludeRightWrist: false,
};

export const STATUS_COLORS: Record<JointStatus, string> = {
  green: '#16a34a',
  yellow: '#d97706',
  red: '#dc2626',
  low_confidence: '#94a3b8',
};

export const STATUS_LABELS: Record<JointStatus, string> = {
  green: 'Good',
  yellow: 'Adjust',
  red: 'Fix',
  low_confidence: 'Hidden',
};
