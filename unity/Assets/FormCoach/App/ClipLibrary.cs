using System.Collections.Generic;
using FormCoach.PoseEngine;
using Newtonsoft.Json;
using UnityEngine;

namespace FormCoach.App
{
    /// <summary>
    /// Holds recorded clip JSONs packed into the APK under Assets/FormCoach/Clips/.
    /// Synced automatically by ClipLibraryBuilder at editor load and before build.
    /// </summary>
    [CreateAssetMenu(menuName = "FormCoach/Clip Library")]
    public sealed class ClipLibrary : ScriptableObject
    {
        public const string ResourcePath = "FormCoachClipLibrary";

        public TextAsset[] clipFiles = new TextAsset[0];

        Dictionary<string, List<RecordedClipDto>> _cache;

        public static ClipLibrary Load()
        {
            var lib = Resources.Load<ClipLibrary>(ResourcePath);
            if (lib == null) Debug.LogWarning("[FormCoach] ClipLibrary asset missing from Resources.");
            return lib;
        }

        void EnsureCache()
        {
            if (_cache != null) return;
            _cache = new Dictionary<string, List<RecordedClipDto>>();
            if (clipFiles == null) return;
            foreach (var file in clipFiles)
            {
                if (file == null) continue;
                try
                {
                    var dto = JsonConvert.DeserializeObject<RecordedClipDto>(file.text);
                    if (dto == null || dto.Version != 1 || dto.Frames == null || dto.Frames.Length == 0 || string.IsNullOrEmpty(dto.Pose))
                    {
                        Debug.LogWarning($"[FormCoach] Skipping invalid clip {file.name}");
                        continue;
                    }
                    if (!_cache.TryGetValue(dto.Pose, out var list))
                    {
                        list = new List<RecordedClipDto>();
                        _cache[dto.Pose] = list;
                    }
                    list.Add(dto);
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[FormCoach] Failed parsing clip {file.name}: {e.Message}");
                }
            }
        }

        public int CountForPose(string pose)
        {
            EnsureCache();
            return !string.IsNullOrEmpty(pose) && _cache.TryGetValue(pose, out var list) ? list.Count : 0;
        }

        public RecordedClipDto Get(string pose, int index = 0)
        {
            EnsureCache();
            if (string.IsNullOrEmpty(pose) || !_cache.TryGetValue(pose, out var list) || list.Count == 0)
                return null;
            int idx = ((index % list.Count) + list.Count) % list.Count;
            return list[idx];
        }
    }
}
