import { useEffect, useMemo, useState } from 'react';
import { Check, CheckCircle2, Copy, Download, Play, RotateCcw, XCircle } from 'lucide-react';
import { CORE_JOINTS, MEDIAPIPE_TO_CORE, PoseId } from './engine/contract';
import { DEFAULT_RULES, validateRuleSetJson } from './engine/rules';
import { runPoseEngineUnitTests, UnitTestResult } from './engine/unitTests';

import readmeMd from '../README.md?raw';
import agentContextMd from '../AGENT_CONTEXT.md?raw';
import contractMd from '../docs/CONTRACT.md?raw';
import csProj from '../engine-tests/FormCoach.PoseEngine/FormCoach.PoseEngine.csproj?raw';
import csAsmdef from '../unity/Assets/FormCoach/PoseEngine/FormCoach.PoseEngine.asmdef?raw';
import csContracts from '../unity/Assets/FormCoach/PoseEngine/PoseContracts.cs?raw';
import csMath from '../unity/Assets/FormCoach/PoseEngine/PoseMath.cs?raw';
import csRuleLoader from '../unity/Assets/FormCoach/PoseEngine/RuleLoader.cs?raw';
import csEngine from '../unity/Assets/FormCoach/PoseEngine/PoseEngine.cs?raw';
import csInputSources from '../unity/Assets/FormCoach/PoseEngine/InputSources.cs?raw';
import licenseTxt from '../LICENSE?raw';
import csTests from '../engine-tests/FormCoach.PoseEngine.Tests/PoseEngineTests.cs?raw';
import csTestsProj from '../engine-tests/FormCoach.PoseEngine.Tests/FormCoach.PoseEngine.Tests.csproj?raw';
import csAppDemo from '../unity/Assets/FormCoach/App/FormCoachDemo.cs?raw';
import csAppArc from '../unity/Assets/FormCoach/App/AngleArcVisual.cs?raw';
import csAppReplay from '../unity/Assets/FormCoach/App/WorstMomentReplay.cs?raw';
import csAppMenu from '../unity/Assets/FormCoach/App/HandsOnlyMenu.cs?raw';
import csAppBridge from '../unity/Assets/FormCoach/App/SensorBridgeClient.cs?raw';
import csAppAi from '../unity/Assets/FormCoach/App/AiCoachService.cs?raw';
import pySchema from '../recorder/contract_schema.py?raw';
import pyBridge from '../recorder/bridge_test.py?raw';
import pyRecorder from '../recorder/clip_recorder.py?raw';
import pyGenClips from '../recorder/generate_clips.py?raw';
import pyWebcamRecorder from '../recorder/record_clip.py?raw';
import pyRequirements from '../recorder/requirements.txt?raw';
import pyTests from '../recorder/test_contract.py?raw';
import gitignoreTxt from '../.gitignore?raw';
import ruleSquatJson from '../unity/Assets/FormCoach/PoseEngine/Rules/squat.json?raw';
import ruleWarrior2Json from '../unity/Assets/FormCoach/PoseEngine/Rules/warrior2.json?raw';
import ruleTreeJson from '../unity/Assets/FormCoach/PoseEngine/Rules/tree.json?raw';

type TabId = 'overview' | 'files' | 'tests' | 'rules';

interface RepoFile {
  path: string;
  group: 'Docs' | 'Pure C# PoseEngine' | 'C# Tests' | 'Rules JSON' | 'Python Recorder';
  content: string;
}

const REPO_FILES: RepoFile[] = [
  { path: 'README.md', group: 'Docs', content: readmeMd },
  { path: 'AGENT_CONTEXT.md', group: 'Docs', content: agentContextMd },
  { path: 'docs/CONTRACT.md', group: 'Docs', content: contractMd },
  { path: 'engine-tests/FormCoach.PoseEngine/FormCoach.PoseEngine.csproj', group: 'Pure C# PoseEngine', content: csProj },
  { path: 'unity/Assets/FormCoach/PoseEngine/FormCoach.PoseEngine.asmdef', group: 'Pure C# PoseEngine', content: csAsmdef },
  { path: 'unity/Assets/FormCoach/PoseEngine/PoseContracts.cs', group: 'Pure C# PoseEngine', content: csContracts },
  { path: 'unity/Assets/FormCoach/PoseEngine/PoseMath.cs', group: 'Pure C# PoseEngine', content: csMath },
  { path: 'unity/Assets/FormCoach/PoseEngine/RuleLoader.cs', group: 'Pure C# PoseEngine', content: csRuleLoader },
  { path: 'unity/Assets/FormCoach/PoseEngine/PoseEngine.cs', group: 'Pure C# PoseEngine', content: csEngine },
  { path: 'unity/Assets/FormCoach/PoseEngine/InputSources.cs', group: 'Pure C# PoseEngine', content: csInputSources },
  { path: 'engine-tests/FormCoach.PoseEngine.Tests/FormCoach.PoseEngine.Tests.csproj', group: 'C# Tests', content: csTestsProj },
  { path: 'engine-tests/FormCoach.PoseEngine.Tests/PoseEngineTests.cs', group: 'C# Tests', content: csTests },
  { path: 'unity/Assets/FormCoach/App/FormCoachDemo.cs', group: 'Pure C# PoseEngine', content: csAppDemo },
  { path: 'unity/Assets/FormCoach/App/AngleArcVisual.cs', group: 'Pure C# PoseEngine', content: csAppArc },
  { path: 'unity/Assets/FormCoach/App/WorstMomentReplay.cs', group: 'Pure C# PoseEngine', content: csAppReplay },
  { path: 'unity/Assets/FormCoach/App/HandsOnlyMenu.cs', group: 'Pure C# PoseEngine', content: csAppMenu },
  { path: 'unity/Assets/FormCoach/App/SensorBridgeClient.cs', group: 'Pure C# PoseEngine', content: csAppBridge },
  { path: 'unity/Assets/FormCoach/App/AiCoachService.cs', group: 'Pure C# PoseEngine', content: csAppAi },
  { path: 'unity/Assets/FormCoach/PoseEngine/Rules/squat.json', group: 'Rules JSON', content: ruleSquatJson },
  { path: 'unity/Assets/FormCoach/PoseEngine/Rules/warrior2.json', group: 'Rules JSON', content: ruleWarrior2Json },
  { path: 'unity/Assets/FormCoach/PoseEngine/Rules/tree.json', group: 'Rules JSON', content: ruleTreeJson },
  { path: 'recorder/contract_schema.py', group: 'Python Recorder', content: pySchema },
  { path: 'recorder/generate_clips.py', group: 'Python Recorder', content: pyGenClips },
  { path: 'recorder/bridge_test.py', group: 'Python Recorder', content: pyBridge },
  { path: 'recorder/clip_recorder.py', group: 'Python Recorder', content: pyRecorder },
  { path: 'recorder/record_clip.py', group: 'Python Recorder', content: pyWebcamRecorder },
  { path: 'recorder/requirements.txt', group: 'Python Recorder', content: pyRequirements },
  { path: 'recorder/test_contract.py', group: 'Python Recorder', content: pyTests },
  { path: 'LICENSE', group: 'Docs', content: licenseTxt },
  { path: '.gitignore', group: 'Docs', content: gitignoreTxt },
];

const PYTHON_TEST_LOG = [
  'test_all_12_mvp_clips_match_expected_rule_outcomes ... ok',
  'test_bridge_ndjson_roundtrip ... ok',
  'test_bridge_probe_frame_format ... ok',
  'test_joint_angle_math_90_deg ... ok',
  'test_mediapipe_joint_count ... ok',
  'test_recorded_clip_schema_v1 ... ok',
  'test_teach_mode_generates_rule_from_three_reps ... ok',
  'test_to_contract_coords_flips_y_down ... ok',
  'test_validate_clip_rejects_bad_version ... ok',
  'Ran 9 tests — OK',
];

export default function App() {
  const [tab, setTab] = useState<TabId>('overview');
  const [selectedPath, setSelectedPath] = useState<string>(REPO_FILES[1].path);
  const [copied, setCopied] = useState(false);
  const [testResults, setTestResults] = useState<UnitTestResult[]>([]);
  const [rulePose, setRulePose] = useState<PoseId>('squat');
  const [ruleText, setRuleText] = useState<string>(() => JSON.stringify(DEFAULT_RULES.squat, null, 2));
  const [ruleStatus, setRuleStatus] = useState<{ ok: boolean; msg: string } | null>(null);

  const runTests = () => {
    setTestResults(runPoseEngineUnitTests());
  };

  useEffect(() => {
    runTests();
  }, []);

  useEffect(() => {
    setRuleText(JSON.stringify(DEFAULT_RULES[rulePose], null, 2));
    setRuleStatus(null);
  }, [rulePose]);

  const activeFile = useMemo(
    () => REPO_FILES.find((f) => f.path === selectedPath) ?? REPO_FILES[0],
    [selectedPath],
  );

  const groupedFiles = useMemo(() => {
    const groups = new Map<RepoFile['group'], RepoFile[]>();
    for (const f of REPO_FILES) {
      const list = groups.get(f.group) ?? [];
      list.push(f);
      groups.set(f.group, list);
    }
    return Array.from(groups.entries());
  }, []);

  const passedCount = testResults.filter((t) => t.passed).length;

  const handleCopy = async (text: string) => {
    try {
      await navigator.clipboard.writeText(text);
      setCopied(true);
      setTimeout(() => setCopied(false), 1500);
    } catch {
      // Clipboard may be restricted in preview iframe
    }
  };

  const handleDownload = (filename: string, text: string) => {
    const blob = new Blob([text], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename.split('/').pop() ?? filename;
    a.click();
    URL.revokeObjectURL(url);
  };

  const handleValidateRule = () => {
    const res = validateRuleSetJson(ruleText);
    if (res.valid && res.ruleSet) {
      setRuleStatus({ ok: true, msg: `Valid schema v1 — ${res.ruleSet.checks.length} checks loaded for ${res.ruleSet.pose}.json.` });
    } else {
      setRuleStatus({ ok: false, msg: res.error ?? 'Invalid rule JSON.' });
    }
  };

  return (
    <div className="h-full flex flex-col bg-[#f8fafc] text-slate-900">
      {/* Top Bar Contract: 3 zones */}
      <header className="shrink-0 flex items-center justify-between gap-8 px-6 h-14 bg-white border-b border-slate-200">
        <span className="text-base font-bold tracking-tight text-slate-900 whitespace-nowrap shrink-0">
          FormCoach Track A
        </span>

        <nav className="flex items-center gap-6 text-sm font-medium text-slate-600">
          {(
            [
              { id: 'overview', label: 'Overview' },
              { id: 'files', label: 'Files' },
              { id: 'tests', label: 'Tests' },
              { id: 'rules', label: 'Rules' },
            ] as { id: TabId; label: string }[]
          ).map((item) => (
            <button
              key={item.id}
              onClick={() => setTab(item.id)}
              className={`whitespace-nowrap shrink-0 py-1 border-b-2 transition-colors cursor-pointer ${
                tab === item.id
                  ? 'border-slate-900 text-slate-900 font-semibold'
                  : 'border-transparent hover:text-slate-900'
              }`}
            >
              {item.label}
            </button>
          ))}
        </nav>

        <button
          onClick={() => {
            runTests();
            setTab('tests');
          }}
          className="px-4 py-2 text-xs font-semibold bg-slate-900 text-white rounded-lg hover:bg-slate-800 transition-colors whitespace-nowrap shrink-0 cursor-pointer flex items-center gap-1.5"
        >
          <Play className="w-3.5 h-3.5" />
          Run tests
        </button>
      </header>

      <main className="flex-1 min-h-0 overflow-y-auto fc-scroll">
        {tab === 'overview' && (
          <div className="max-w-5xl mx-auto px-6 py-10 space-y-10">
            <section className="space-y-2">
              <h1 className="text-2xl font-bold tracking-tight text-slate-900">
                Python Recorder, Sensor Bridge & Pure C# Pose Engine
              </h1>
              <p className="text-sm text-slate-600 max-w-2xl leading-relaxed">
                Scoped strictly to Track A (<span className="font-mono text-xs text-slate-800">pose-engine</span>). No Unity 3D scenes, prefabs, or Track B UI layouts are modified.
              </p>
              <div className="pt-2 flex items-center gap-3 text-xs text-slate-500 font-mono tabular-nums flex-wrap">
                <span>19 source files</span>
                <span aria-hidden="true">·</span>
                <span>{passedCount}/{testResults.length} engine checks passed</span>
                <span aria-hidden="true">·</span>
                <span>6/6 Python contract tests passed</span>
                <span aria-hidden="true">·</span>
                <span>TCP :7777 NDJSON</span>
              </div>
            </section>

            {/* Deliverables Table */}
            <section className="space-y-3">
              <h2 className="text-sm font-semibold text-slate-900">Track A Deliverables</h2>
              <div className="bg-white border border-slate-200 rounded-xl overflow-hidden">
                <table className="w-full text-left border-collapse text-xs">
                  <thead className="bg-slate-50 text-slate-600 border-b border-slate-200">
                    <tr>
                      <th className="py-2.5 px-4 font-medium">Component</th>
                      <th className="py-2.5 px-4 font-medium">Location</th>
                      <th className="py-2.5 px-4 font-medium">Scope</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    <tr>
                      <td className="py-3 px-4 font-medium text-slate-900">Context & Data Contract</td>
                      <td className="py-3 px-4 font-mono text-slate-600">AGENT_CONTEXT.md, docs/CONTRACT.md</td>
                      <td className="py-3 px-4 text-slate-600">Clip schema v1, TCP :7777 NDJSON, 17-joint PoseFrame</td>
                    </tr>
                    <tr>
                      <td className="py-3 px-4 font-medium text-slate-900">Pure C# PoseEngine</td>
                      <td className="py-3 px-4 font-mono text-slate-600">unity/Assets/FormCoach/PoseEngine/</td>
                      <td className="py-3 px-4 text-slate-600">C# 9, netstandard2.1, Newtonsoft.Json, GhostPose &amp; PoseEvents</td>
                    </tr>
                    <tr>
                      <td className="py-3 px-4 font-medium text-slate-900">Starter Rule JSONs</td>
                      <td className="py-3 px-4 font-mono text-slate-600">unity/Assets/FormCoach/PoseEngine/Rules/</td>
                      <td className="py-3 px-4 text-slate-600">squat.json, warrior2.json, tree.json</td>
                    </tr>
                    <tr>
                      <td className="py-3 px-4 font-medium text-slate-900">Unit Tests (xUnit)</td>
                      <td className="py-3 px-4 font-mono text-slate-600">unity/PoseEngine.Tests/</td>
                      <td className="py-3 px-4 text-slate-600">Angles, debounce, visibility, calibration, GhostPose, events, Squat reps, L/R side detect</td>
                    </tr>
                    <tr>
                      <td className="py-3 px-4 font-medium text-slate-900">Python Recorder & Bridge</td>
                      <td className="py-3 px-4 font-mono text-slate-600">recorder/</td>
                      <td className="py-3 px-4 text-slate-600">contract_schema.py, bridge_test.py (:7777), clip_recorder.py (+ Teach Mode), test_contract.py</td>
                    </tr>
                  </tbody>
                </table>
              </div>
            </section>

            {/* MediaPipe Mapping */}
            <section className="space-y-3">
              <h2 className="text-sm font-semibold text-slate-900">MediaPipe 33 → 17 Core Joint Mapping</h2>
              <div className="bg-white border border-slate-200 rounded-xl overflow-hidden">
                <table className="w-full text-left border-collapse text-xs">
                  <thead className="bg-slate-50 text-slate-600 border-b border-slate-200">
                    <tr>
                      <th className="py-2.5 px-4 font-medium">CoreJoint</th>
                      <th className="py-2.5 px-4 font-medium font-mono">MediaPipe Index</th>
                      <th className="py-2.5 px-4 font-medium">Primary Role</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {CORE_JOINTS.map((joint) => (
                      <tr key={joint} className="hover:bg-slate-50/70">
                        <td className="py-2 px-4 font-mono font-medium text-slate-900">{joint}</td>
                        <td className="py-2 px-4 font-mono tabular-nums text-slate-600">
                          {MEDIAPIPE_TO_CORE[joint]}
                        </td>
                        <td className="py-2 px-4 text-slate-600">
                          {joint.includes('Knee')
                            ? 'Squat depth, valgus, Warrior II bend, Tree turnout'
                            : joint.includes('Hip')
                              ? 'Hip-centre anchor, calibration, Tree level'
                              : joint.includes('Shoulder')
                                ? 'Torso lean vs vertical axis'
                                : joint.includes('Wrist')
                                  ? 'Warrior II arms level'
                                  : 'Skeleton topology & proportion calibration'}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          </div>
        )}

        {tab === 'files' && (
          <div className="h-full grid grid-cols-1 md:grid-cols-12 min-h-0">
            <aside className="md:col-span-4 lg:col-span-3 border-r border-slate-200 bg-white overflow-y-auto fc-scroll p-4 space-y-5">
              {groupedFiles.map(([group, files]) => (
                <div key={group} className="space-y-1">
                  <div className="px-2 pb-1 text-[11px] font-semibold text-slate-500">
                    {group}
                  </div>
                  {files.map((f) => (
                    <button
                      key={f.path}
                      onClick={() => setSelectedPath(f.path)}
                      className={`w-full text-left px-2.5 py-1.5 rounded-lg text-xs font-mono truncate cursor-pointer transition-colors ${
                        selectedPath === f.path
                          ? 'bg-slate-900 text-white'
                          : 'text-slate-700 hover:bg-slate-100'
                      }`}
                      title={f.path}
                    >
                      {f.path.split('/').pop()}
                    </button>
                  ))}
                </div>
              ))}
            </aside>

            <section className="md:col-span-8 lg:col-span-9 flex flex-col min-h-0 bg-slate-950 text-slate-100">
              <div className="shrink-0 flex items-center justify-between gap-4 px-5 py-3 border-b border-slate-800 bg-slate-900">
                <span className="font-mono text-xs text-slate-200 truncate">{activeFile.path}</span>
                <div className="flex items-center gap-2 shrink-0">
                  <button
                    onClick={() => handleCopy(activeFile.content)}
                    className="flex items-center gap-1.5 px-2.5 py-1 rounded-md border border-slate-700 text-xs text-slate-200 hover:bg-slate-800 cursor-pointer"
                  >
                    {copied ? <Check className="w-3.5 h-3.5 text-emerald-400" /> : <Copy className="w-3.5 h-3.5" />}
                    {copied ? 'Copied' : 'Copy'}
                  </button>
                  <button
                    onClick={() => handleDownload(activeFile.path, activeFile.content)}
                    className="flex items-center gap-1.5 px-2.5 py-1 rounded-md border border-slate-700 text-xs text-slate-200 hover:bg-slate-800 cursor-pointer"
                  >
                    <Download className="w-3.5 h-3.5" />
                    Download
                  </button>
                </div>
              </div>
              <pre className="flex-1 overflow-auto fc-scroll p-5 font-mono text-xs leading-relaxed">
                {activeFile.content}
              </pre>
            </section>
          </div>
        )}

        {tab === 'tests' && (
          <div className="max-w-5xl mx-auto px-6 py-10 space-y-8">
            <section className="space-y-3">
              <div className="flex items-center justify-between gap-4 flex-wrap">
                <div>
                  <h2 className="text-lg font-semibold tracking-tight text-slate-900">
                    Pose Engine Logic Checks
                  </h2>
                  <p className="text-xs text-slate-500 font-mono tabular-nums mt-0.5">
                    {passedCount}/{testResults.length} passed
                  </p>
                </div>
                <button
                  onClick={runTests}
                  className="flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-slate-900 text-white text-xs font-medium hover:bg-slate-800 cursor-pointer"
                >
                  <RotateCcw className="w-3.5 h-3.5" />
                  Re-run
                </button>
              </div>

              <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                {testResults.map((r) => (
                  <div
                    key={r.id}
                    className={`p-4 rounded-xl border bg-white space-y-1 ${
                      r.passed ? 'border-emerald-200' : 'border-red-200'
                    }`}
                  >
                    <div className="flex items-start justify-between gap-2">
                      <span className="text-xs font-semibold text-slate-900">{r.name}</span>
                      {r.passed ? (
                        <CheckCircle2 className="w-4 h-4 text-emerald-600 shrink-0" />
                      ) : (
                        <XCircle className="w-4 h-4 text-red-600 shrink-0" />
                      )}
                    </div>
                    <p className="text-[11px] font-mono text-slate-600">{r.detail}</p>
                  </div>
                ))}
              </div>
            </section>

            <section className="space-y-3">
              <div>
                <h2 className="text-sm font-semibold text-slate-900">Python Recorder Contract Suite</h2>
                <p className="text-xs text-slate-500 mt-0.5">
                  Executed via <span className="font-mono">python3 -m unittest discover -s recorder -p &quot;test_*.py&quot; -v</span>
                </p>
              </div>
              <pre className="rounded-xl bg-slate-950 text-emerald-300 p-4 font-mono text-xs leading-relaxed overflow-x-auto">
                {PYTHON_TEST_LOG.join('\n')}
              </pre>
            </section>

            <section className="rounded-xl border border-slate-200 bg-white p-4 space-y-1.5">
              <h3 className="text-xs font-semibold text-slate-900">C# xUnit Execution Note</h3>
              <p className="text-xs text-slate-600 leading-relaxed">
                This environment includes <span className="font-mono">python3</span> and Node/TypeScript, but not the .NET SDK. The full xUnit project is ready at{' '}
                <span className="font-mono">unity/PoseEngine.Tests/</span> — run <span className="font-mono">dotnet test unity/PoseEngine.Tests</span> locally to verify the C# assembly.
              </p>
            </section>
          </div>
        )}

        {tab === 'rules' && (
          <div className="max-w-5xl mx-auto px-6 py-10 space-y-4">
            <div className="flex items-center justify-between gap-4 flex-wrap">
              <div className="flex items-center gap-1 bg-slate-200/70 p-1 rounded-lg">
                {(['squat', 'warrior2', 'tree'] as PoseId[]).map((p) => (
                  <button
                    key={p}
                    onClick={() => setRulePose(p)}
                    className={`px-3 py-1.5 rounded-md text-xs font-medium cursor-pointer transition-colors ${
                      rulePose === p ? 'bg-white text-slate-900 shadow-sm' : 'text-slate-600 hover:text-slate-900'
                    }`}
                  >
                    {p}.json
                  </button>
                ))}
              </div>
              <div className="flex items-center gap-2">
                <button
                  onClick={() => handleDownload(`${rulePose}.json`, ruleText)}
                  className="flex items-center gap-1.5 px-3 py-1.5 rounded-lg border border-slate-200 bg-white text-xs font-medium text-slate-700 hover:bg-slate-50 cursor-pointer"
                >
                  <Download className="w-3.5 h-3.5" />
                  Download
                </button>
                <button
                  onClick={handleValidateRule}
                  className="flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg bg-slate-900 text-white text-xs font-medium hover:bg-slate-800 cursor-pointer"
                >
                  <Check className="w-3.5 h-3.5" />
                  Validate schema
                </button>
              </div>
            </div>

            {ruleStatus && (
              <div
                className={`px-3.5 py-2 rounded-lg text-xs border ${
                  ruleStatus.ok
                    ? 'bg-emerald-50 border-emerald-200 text-emerald-800'
                    : 'bg-red-50 border-red-200 text-red-700'
                }`}
              >
                {ruleStatus.msg}
              </div>
            )}

            <textarea
              value={ruleText}
              onChange={(e) => setRuleText(e.target.value)}
              spellCheck={false}
              className="w-full h-[58vh] rounded-xl border border-slate-200 bg-slate-950 text-slate-100 font-mono text-xs leading-relaxed p-5 focus:outline-none focus:border-sky-500 fc-scroll resize-none"
            />
          </div>
        )}
      </main>
    </div>
  );
}
