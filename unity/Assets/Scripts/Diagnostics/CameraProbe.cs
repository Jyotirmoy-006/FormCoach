using System.Collections;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace FormCoach.Diagnostics
{
    // Phase 1 feasibility probe: can the app read a camera inside the PICO emulator?
    // Logs device list, resolution, frames per second and mean brightness to logcat
    // (filter: "[CameraProbe]"). Brightness that changes when you move proves real webcam frames.
    // Also shows the feed on a quad 1.5 m in front of the start position.
    public class CameraProbe : MonoBehaviour
    {
        const string Tag = "[CameraProbe]";
        WebCamTexture _cam;
        int _framesThisWindow;

        // Off by default: it holds the webcam, which the emulator's webcam hand tracking also needs.
        // Enable with: adb shell touch /sdcard/Android/data/com.formcoach.app/files/camprobe
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!System.IO.File.Exists(System.IO.Path.Combine(Application.persistentDataPath, "camprobe")))
            {
                Debug.Log($"{Tag} disabled (no camprobe flag file)");
                return;
            }
            new GameObject("CameraProbe").AddComponent<CameraProbe>();
        }

        IEnumerator Start()
        {
#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                Debug.Log($"{Tag} requesting CAMERA permission");
                Permission.RequestUserPermission(Permission.Camera);
                float t = 0f;
                while (!Permission.HasUserAuthorizedPermission(Permission.Camera) && t < 15f)
                {
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            Debug.Log($"{Tag} permission granted={Permission.HasUserAuthorizedPermission(Permission.Camera)}");
#endif
            var devices = WebCamTexture.devices;
            Debug.Log($"{Tag} devices={devices.Length}");
            foreach (var d in devices)
                Debug.Log($"{Tag}  device name='{d.name}' front={d.isFrontFacing} kind={d.kind}");

            if (devices.Length == 0)
            {
                Debug.Log($"{Tag} RESULT=NO_CAMERA");
                yield break;
            }

            var pick = devices[0];
            foreach (var d in devices)
                if (d.isFrontFacing) { pick = d; break; }

            _cam = new WebCamTexture(pick.name, 640, 480, 30);
            _cam.Play();
            Debug.Log($"{Tag} opened '{pick.name}'");
            ShowOnQuad();
            StartCoroutine(Report());
        }

        void Update()
        {
            if (_cam != null && _cam.didUpdateThisFrame) _framesThisWindow++;
        }

        IEnumerator Report()
        {
            float prevLuma = -1f;
            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForSecondsRealtime(2f);
                if (_cam == null) yield break;
                float luma = MeanLuma(_cam);
                float delta = prevLuma < 0 ? 0 : Mathf.Abs(luma - prevLuma);
                Debug.Log($"{Tag} playing={_cam.isPlaying} size={_cam.width}x{_cam.height} fps={_framesThisWindow / 2f:0.0} luma={luma:0.0} dLuma={delta:0.0}");
                _framesThisWindow = 0;
                prevLuma = luma;
            }
        }

        static float MeanLuma(WebCamTexture cam)
        {
            if (cam.width < 16) return 0f;
            var px = cam.GetPixels32();
            long sum = 0; int n = 0;
            for (int i = 0; i < px.Length; i += 97) // sparse sample is enough
            {
                var c = px[i];
                sum += (c.r * 299 + c.g * 587 + c.b * 114) / 1000;
                n++;
            }
            return n == 0 ? 0f : (float)sum / n;
        }

        void ShowOnQuad()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            if (shader == null) { Debug.Log($"{Tag} no unlit shader in build; skipping preview quad"); return; }
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "CameraPreview";
            quad.transform.position = new Vector3(0f, 1.4f, 1.5f);
            quad.transform.localScale = new Vector3(0.8f, 0.6f, 1f);
            var mat = new Material(shader);
            mat.mainTexture = _cam;
            quad.GetComponent<Renderer>().material = mat;
        }

        void OnDestroy()
        {
            if (_cam != null) _cam.Stop();
        }
    }
}
