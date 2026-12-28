import {
  CalibratedBones,
  CORE_JOINTS,
  CoreJoint,
  MEDIAPIPE_TO_CORE,
  PoseFrame,
  PoseId,
  RecordedClip,
  SensorBridgeMessage,
  SimulatorParams,
  Vec3,
} from './contract';
import { clamp, DEFAULT_BONES, DEG_TO_RAD, lerp, midpoint, v3 } from './math';

const MEDIAPIPE_NAMES = [
  'nose',
  'left_eye_inner',
  'left_eye',
  'left_eye_outer',
  'right_eye_inner',
  'right_eye',
  'right_eye_outer',
  'left_ear',
  'right_ear',
  'mouth_left',
  'mouth_right',
  'left_shoulder',
  'right_shoulder',
  'left_elbow',
  'right_elbow',
  'left_wrist',
  'right_wrist',
  'left_pinky',
  'right_pinky',
  'left_index',
  'right_index',
  'left_thumb',
  'right_thumb',
  'left_hip',
  'right_hip',
  'left_knee',
  'right_knee',
  'left_ankle',
  'right_ankle',
  'left_heel',
  'right_heel',
  'left_foot_index',
  'right_foot_index',
];

function coreMapToMediaPipeMsg(
  joints: Record<CoreJoint, { pos: Vec3; conf?: number }>,
  t: number,
  ok = true,
): SensorBridgeMessage {
  const world: [number, number, number][] = Array.from({ length: 33 }, () => [0, 0, 0]);
  const vis: number[] = Array.from({ length: 33 }, () => 0.96);

  for (const k of CORE_JOINTS) {
    const idx = MEDIAPIPE_TO_CORE[k];
    const p = joints[k].pos;
    world[idx] = [Number(p.x.toFixed(4)), Number(p.y.toFixed(4)), Number(p.z.toFixed(4))];
    vis[idx] = Number((joints[k].conf ?? 0.97).toFixed(3));
  }

  return { t: Number(t.toFixed(3)), ok, world, vis };
}

/**
 * Generates an articulated 3D pose frame driven directly by SimulatorParams.
 * Also reused to synthesize clean deterministic Recorded Clips at 30 FPS.
 */
export function buildSimulatedPoseFrame(
  pose: PoseId,
  params: SimulatorParams,
  bones: CalibratedBones = DEFAULT_BONES,
  timestampSeconds = 0,
): PoseFrame {
  const halfHip = bones.hipWidth * 0.5;
  const halfSh = bones.shoulderWidth * 0.5;
  const joints = {} as Record<CoreJoint, { pos: Vec3; conf: number }>;

  const setJ = (k: CoreJoint, p: Vec3, conf = 0.97) => {
    let c = conf;
    if (params.occludeLeftKnee && k === 'LeftKnee') c = 0.28;
    if (params.occludeRightWrist && k === 'RightWrist') c = 0.24;
    joints[k] = { pos: p, conf: c };
  };

  if (pose === 'squat') {
    const d = clamp(params.squatDepth, 0, 1);
    const hipFlexDeg = lerp(2, 68, d);
    const torsoTiltDeg = lerp(3, 18, d) + params.squatTorsoLean * d;
    const shinBackDeg = lerp(0, 18, d);
    const stanceHalf = halfHip + 0.05;
    const valgusMeters = Math.tan(clamp(params.squatKneeCave, -15, 35) * DEG_TO_RAD) * bones.thigh * 0.65 * d;

    const hRad = hipFlexDeg * DEG_TO_RAD;
    const tRad = torsoTiltDeg * DEG_TO_RAD;
    const sRad = shinBackDeg * DEG_TO_RAD;

    // Ground the feet flush on y = 0.04 (heels/toes touch y = 0)
    const ankleY = 0.06;
    const kneeY = ankleY + Math.cos(sRad) * bones.shin;
    const kneeZ = Math.sin(sRad) * bones.shin;
    const hipY = kneeY + Math.cos(hRad) * bones.thigh;
    const hipZ = kneeZ - Math.sin(hRad) * bones.thigh;

    setJ('LeftHip', v3(halfHip, hipY, hipZ));
    setJ('RightHip', v3(-halfHip, hipY, hipZ));

    const shY = hipY + Math.cos(tRad) * bones.torsoLength;
    const shZ = hipZ + Math.sin(tRad) * bones.torsoLength;
    setJ('LeftShoulder', v3(halfSh, shY, shZ));
    setJ('RightShoulder', v3(-halfSh, shY, shZ));
    setJ('Nose', v3(0, shY + Math.cos(tRad * 0.55) * bones.headOffset, shZ + Math.sin(tRad * 0.55) * bones.headOffset + 0.02));

    const armElevRad = lerp(12, 82, d) * DEG_TO_RAD;
    for (const s of ['Left', 'Right'] as const) {
      const sign = s === 'Left' ? 1 : -1;
      const sh = joints[`${s}Shoulder`].pos;
      const elbow = v3(
        sh.x + sign * 0.04,
        sh.y - Math.cos(armElevRad) * bones.upperArm,
        sh.z + Math.sin(armElevRad) * bones.upperArm,
      );
      const wrist = v3(
        elbow.x,
        elbow.y - Math.cos(armElevRad + 0.06) * bones.forearm,
        elbow.z + Math.sin(armElevRad + 0.06) * bones.forearm,
      );
      setJ(`${s}Elbow`, elbow);
      setJ(`${s}Wrist`, wrist);

      const kneeX = sign * (stanceHalf + 0.03 * d) - sign * valgusMeters;
      setJ(`${s}Knee`, v3(kneeX, kneeY, kneeZ));
      setJ(`${s}Ankle`, v3(sign * stanceHalf, ankleY, 0));
      setJ(`${s}Heel`, v3(sign * stanceHalf, 0.025, -0.05));
      setJ(`${s}FootIndex`, v3(sign * (stanceHalf + 0.03), 0.015, bones.foot * 0.85));
    }
  } else if (pose === 'warrior2') {
    const dir = params.warriorSide === 'left' ? 1 : -1;
    const frontPrefix = dir === 1 ? 'Left' : 'Right';
    const backPrefix = dir === 1 ? 'Right' : 'Left';

    // Convert desired interior knee angle (e.g. 90..150 deg) into thigh angle
    const kneeInterior = clamp(params.warriorKneeBend, 78, 165);
    const flexRad = (180 - kneeInterior) * DEG_TO_RAD;
    const thighFromVert = clamp(flexRad, 0.12, 1.48);

    const ankleY = 0.06;
    const frontKneeY = ankleY + bones.shin * 0.98;
    const hipY = frontKneeY + Math.cos(thighFromVert) * bones.thigh;
    const frontKneeX = dir * (halfHip + Math.sin(thighFromVert) * bones.thigh);
    const backFootX = -dir * (halfHip + 0.44 + (1 - Math.cos(thighFromVert)) * 0.16);

    const torsoRad = params.warriorTorsoLean * DEG_TO_RAD;
    const armTiltRad = params.warriorArmTilt * DEG_TO_RAD;

    setJ('LeftHip', v3(halfHip, hipY, 0));
    setJ('RightHip', v3(-halfHip, hipY, 0));
    const shMid = v3(dir * Math.sin(torsoRad) * bones.torsoLength, hipY + Math.cos(torsoRad) * bones.torsoLength, 0);
    setJ('LeftShoulder', v3(shMid.x + halfSh * Math.cos(torsoRad), shMid.y - halfSh * Math.sin(torsoRad) * dir, 0));
    setJ('RightShoulder', v3(shMid.x - halfSh * Math.cos(torsoRad), shMid.y + halfSh * Math.sin(torsoRad) * dir, 0));
    setJ('Nose', v3(shMid.x + dir * 0.05, shMid.y + bones.headOffset, 0.03));

    for (const s of ['Left', 'Right'] as const) {
      const sign = s === 'Left' ? 1 : -1;
      const sh = joints[`${s}Shoulder`].pos;
      const dy = sign * dir * Math.sin(armTiltRad);
      const dx = sign * Math.cos(armTiltRad);
      const elbow = v3(sh.x + dx * bones.upperArm, sh.y + dy * bones.upperArm, 0);
      const wrist = v3(elbow.x + dx * bones.forearm, elbow.y + dy * bones.forearm, 0);
      setJ(`${s}Elbow`, elbow);
      setJ(`${s}Wrist`, wrist);
    }

    // Front bent leg stacked cleanly over ankle
    setJ(`${frontPrefix}Knee`, v3(frontKneeX, frontKneeY, 0.04));
    setJ(`${frontPrefix}Ankle`, v3(frontKneeX, ankleY, 0.04));
    setJ(`${frontPrefix}Heel`, v3(frontKneeX + dir * -0.04, 0.025, 0.02));
    setJ(`${frontPrefix}FootIndex`, v3(frontKneeX + dir * bones.foot * 0.85, 0.015, 0.04));

    // Back straight leg
    const bHip = joints[`${backPrefix}Hip`].pos;
    const bAnkle = v3(backFootX, ankleY, 0);
    setJ(`${backPrefix}Knee`, v3(lerp(bHip.x, bAnkle.x, 0.5), lerp(bHip.y, bAnkle.y, 0.5), 0));
    setJ(`${backPrefix}Ankle`, bAnkle);
    setJ(`${backPrefix}Heel`, v3(bAnkle.x + dir * 0.04, 0.025, -0.03));
    setJ(`${backPrefix}FootIndex`, v3(bAnkle.x - dir * 0.03, 0.015, bones.foot * 0.72));
  } else {
    // Tree Pose
    const dir = params.treeSide === 'left' ? 1 : -1;
    const raisedPrefix = dir === 1 ? 'Left' : 'Right';
    const standingPrefix = dir === 1 ? 'Right' : 'Left';

    const hipTiltRad = params.treeHipTilt * DEG_TO_RAD;
    const torsoRad = params.treeTorsoLean * DEG_TO_RAD;
    const turnoutRad = clamp(params.treeKneeTurnout, 15, 89) * DEG_TO_RAD;

    const ankleY = 0.06;
    const baseHipY = ankleY + bones.shin + bones.thigh;
    const standingHipX = -dir * halfHip;
    const raisedHipX = dir * halfHip;
    const hipDrop = Math.sin(hipTiltRad) * bones.hipWidth * 0.5;

    setJ(`${standingPrefix}Hip`, v3(standingHipX, baseHipY + hipDrop, 0));
    setJ(`${raisedPrefix}Hip`, v3(raisedHipX, baseHipY - hipDrop, 0));

    const hipMid = midpoint(joints.LeftHip.pos, joints.RightHip.pos);
    const shMid = v3(
      hipMid.x - dir * Math.sin(torsoRad) * bones.torsoLength,
      hipMid.y + Math.cos(torsoRad) * bones.torsoLength,
      0,
    );
    setJ('LeftShoulder', v3(shMid.x + halfSh, shMid.y, 0));
    setJ('RightShoulder', v3(shMid.x - halfSh, shMid.y, 0));
    setJ('Nose', v3(shMid.x, shMid.y + bones.headOffset, 0.03));

    for (const s of ['Left', 'Right'] as const) {
      const sign = s === 'Left' ? 1 : -1;
      const sh = joints[`${s}Shoulder`].pos;
      setJ(`${s}Elbow`, v3(sh.x + sign * 0.08, sh.y - bones.upperArm * 0.85, sh.z + 0.14));
      setJ(`${s}Wrist`, v3(shMid.x + sign * 0.03, sh.y - bones.upperArm * 0.45, sh.z + 0.28));
    }

    // Standing leg vertical
    const sHip = joints[`${standingPrefix}Hip`].pos;
    setJ(`${standingPrefix}Knee`, v3(sHip.x, ankleY + bones.shin, 0));
    setJ(`${standingPrefix}Ankle`, v3(sHip.x, ankleY, 0));
    setJ(`${standingPrefix}Heel`, v3(sHip.x, 0.025, -0.05));
    setJ(`${standingPrefix}FootIndex`, v3(sHip.x, 0.015, bones.foot * 0.85));

    // Raised leg turned out by turnoutRad
    const rHip = joints[`${raisedPrefix}Hip`].pos;
    const kneeDrop = 0.24 * bones.thigh;
    const kneeOut = Math.sin(turnoutRad) * bones.thigh * 0.90;
    const kneeFwd = Math.cos(turnoutRad) * bones.thigh * 0.90;
    setJ(`${raisedPrefix}Knee`, v3(rHip.x + dir * kneeOut, rHip.y - kneeDrop, kneeFwd));
    setJ(`${raisedPrefix}Ankle`, v3(sHip.x + dir * 0.05, rHip.y - bones.thigh * 0.72, 0.02));
    setJ(`${raisedPrefix}Heel`, v3(sHip.x + dir * 0.05, rHip.y - bones.thigh * 0.70, 0.02));
    setJ(`${raisedPrefix}FootIndex`, v3(sHip.x + dir * 0.08, rHip.y - bones.thigh * 0.82, 0.05));
  }

  return {
    timestampSeconds,
    isValid: true,
    source: 'simulator',
    joints: Object.fromEntries(
      CORE_JOINTS.map((k) => [k, { position: joints[k].pos, confidence: joints[k].conf }]),
    ) as PoseFrame['joints'],
  };
}

function makeClip(
  pose: PoseId,
  label: string,
  displayName: string,
  description: string,
  side: 'none' | 'left' | 'right',
  view: 'side' | 'front',
  durationSec: number,
  sampler: (t: number, progress: number) => SimulatorParams,
): RecordedClip {
  const fps = 30;
  const total = Math.round(durationSec * fps);
  const frames: SensorBridgeMessage[] = [];

  for (let i = 0; i < total; i++) {
    const t = i / fps;
    const progress = i / Math.max(1, total - 1);
    const params = sampler(t, progress);
    const frame = buildSimulatedPoseFrame(pose, params, DEFAULT_BONES, t);
    const map = {} as Record<CoreJoint, { pos: Vec3; conf: number }>;
    for (const k of CORE_JOINTS) {
      map[k] = { pos: frame.joints[k].position, conf: frame.joints[k].confidence };
    }
    frames.push(coreMapToMediaPipeMsg(map, t, true));
  }

  return {
    version: 1,
    source: 'mediapipe-pose-landmarker-full',
    pose,
    label,
    displayName,
    description,
    side,
    view,
    fps,
    joints: MEDIAPIPE_NAMES,
    frames,
  };
}

/** Deterministic Recorded Clips — default offline mode for judging & testing */
export const RECORDED_CLIPS: RecordedClip[] = [
  makeClip(
    'squat',
    'too_shallow_lean',
    'Too shallow + chest lean',
    '3 reps showing insufficient depth and forward chest collapse on rep 2.',
    'none',
    'side',
    9.0,
    (t) => {
      const cycle = (t % 3.0) / 3.0;
      const wave = 0.5 - 0.5 * Math.cos(cycle * Math.PI * 2);
      const repIdx = Math.floor(t / 3.0);
      const depthScale = repIdx === 1 ? 0.52 : repIdx === 2 ? 0.65 : 0.72;
      const extraLean = repIdx === 1 ? 36 : 22;
      return {
        squatDepth: wave * depthScale,
        squatTorsoLean: extraLean,
        squatKneeCave: repIdx === 1 ? 10 : 5,
        warriorSide: 'right',
        warriorKneeBend: 95,
        warriorArmTilt: 0,
        warriorTorsoLean: 0,
        treeSide: 'right',
        treeHipTilt: 0,
        treeKneeTurnout: 75,
        treeTorsoLean: 0,
        occludeLeftKnee: false,
        occludeRightWrist: false,
      };
    },
  ),
  makeClip(
    'squat',
    'good_reps',
    'Clean 3-rep set',
    'Balanced depth, upright chest, and knee tracking directly over toes.',
    'none',
    'side',
    9.0,
    (t) => {
      const cycle = (t % 3.0) / 3.0;
      const wave = 0.5 - 0.5 * Math.cos(cycle * Math.PI * 2);
      return {
        squatDepth: wave * 0.96,
        squatTorsoLean: 6,
        squatKneeCave: 1,
        warriorSide: 'right',
        warriorKneeBend: 95,
        warriorArmTilt: 0,
        warriorTorsoLean: 0,
        treeSide: 'right',
        treeHipTilt: 0,
        treeKneeTurnout: 75,
        treeTorsoLean: 0,
        occludeLeftKnee: false,
        occludeRightWrist: false,
      };
    },
  ),
  makeClip(
    'squat',
    'knee_cave',
    'Knees caving inward',
    'Good depth with pronounced inward medial knee collapse near the bottom.',
    'none',
    'side',
    9.0,
    (t) => {
      const cycle = (t % 3.0) / 3.0;
      const wave = 0.5 - 0.5 * Math.cos(cycle * Math.PI * 2);
      return {
        squatDepth: wave * 0.92,
        squatTorsoLean: 12,
        squatKneeCave: 24 * wave,
        warriorSide: 'right',
        warriorKneeBend: 95,
        warriorArmTilt: 0,
        warriorTorsoLean: 0,
        treeSide: 'right',
        treeHipTilt: 0,
        treeKneeTurnout: 75,
        treeTorsoLean: 0,
        occludeLeftKnee: false,
        occludeRightWrist: false,
      };
    },
  ),
  makeClip(
    'warrior2',
    'shallow_uneven_arms',
    'Shallow lunge + uneven arms',
    'Right leg forward with high knee angle, tilted arms, and slight torso drift.',
    'right',
    'front',
    6.0,
    (t) => {
      const sway = Math.sin(t * 1.4);
      return {
        squatDepth: 0,
        squatTorsoLean: 0,
        squatKneeCave: 0,
        warriorSide: 'right',
        warriorKneeBend: 132 + sway * 4,
        warriorArmTilt: 16 + sway * 2,
        warriorTorsoLean: 11 + sway * 1.5,
        treeSide: 'right',
        treeHipTilt: 0,
        treeKneeTurnout: 75,
        treeTorsoLean: 0,
        occludeLeftKnee: false,
        occludeRightWrist: false,
      };
    },
  ),
  makeClip(
    'warrior2',
    'clean_left',
    'Clean Warrior II (left)',
    'Left front leg auto-detected with 94° knee bend and level shoulders.',
    'left',
    'front',
    6.0,
    (t) => {
      const sway = Math.sin(t * 1.2);
      return {
        squatDepth: 0,
        squatTorsoLean: 0,
        squatKneeCave: 0,
        warriorSide: 'left',
        warriorKneeBend: 94 + sway * 2,
        warriorArmTilt: 2 + sway * 1,
        warriorTorsoLean: 3 + sway * 0.8,
        treeSide: 'right',
        treeHipTilt: 0,
        treeKneeTurnout: 75,
        treeTorsoLean: 0,
        occludeLeftKnee: false,
        occludeRightWrist: false,
      };
    },
  ),
  makeClip(
    'tree',
    'hip_tilt_narrow_knee',
    'Tilted hips + narrow knee',
    'Standing balance drift causing hip drop and insufficient outward knee opening.',
    'right',
    'front',
    6.0,
    (t) => {
      const wobble = Math.sin(t * 1.7);
      return {
        squatDepth: 0,
        squatTorsoLean: 0,
        squatKneeCave: 0,
        warriorSide: 'right',
        warriorKneeBend: 95,
        warriorArmTilt: 0,
        warriorTorsoLean: 0,
        treeSide: 'right',
        treeHipTilt: 15 + wobble * 3,
        treeKneeTurnout: 38 + wobble * 4,
        treeTorsoLean: 12 + wobble * 2,
        occludeLeftKnee: false,
        occludeRightWrist: false,
      };
    },
  ),
  makeClip(
    'tree',
    'clean_left',
    'Centered Tree Pose (left)',
    'Left leg raised and auto-detected with level pelvis and open hip turnout.',
    'left',
    'front',
    6.0,
    (t) => {
      const breath = Math.sin(t * 1.1);
      return {
        squatDepth: 0,
        squatTorsoLean: 0,
        squatKneeCave: 0,
        warriorSide: 'right',
        warriorKneeBend: 95,
        warriorArmTilt: 0,
        warriorTorsoLean: 0,
        treeSide: 'left',
        treeHipTilt: 2.5 + breath * 1,
        treeKneeTurnout: 76 + breath * 2,
        treeTorsoLean: 2 + breath * 0.8,
        occludeLeftKnee: false,
        occludeRightWrist: false,
      };
    },
  ),
];

export function getClipsForPose(pose: PoseId): RecordedClip[] {
  return RECORDED_CLIPS.filter((c) => c.pose === pose);
}
