using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace FormCoach.Diagnostics
{
    // Phase 1 probe for the Sensor Bridge: can a PC stream joint frames into the app?
    // Listens on TCP 7777. Each line is one JSON frame containing "ts":<seconds>.
    // Echoes "ack <ts>" so the sender can measure round-trip time.
    // Logs frames/second and bytes to logcat with tag "[BridgeProbe]".
    public class BridgeProbe : MonoBehaviour
    {
        const string Tag = "[BridgeProbe]";
        const int Port = 7777;
        Thread _thread;
        volatile bool _run = true;
        int _frames, _bad;
        long _bytes;
        float _nextLog;

        // Off by default in release builds so TCP port 7777 is not bound by the Phase 1 probe.
        // Enable with: adb shell touch /sdcard/Android/data/com.formcoach.app/files/bridgeprobe
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!System.IO.File.Exists(System.IO.Path.Combine(Application.persistentDataPath, "bridgeprobe")))
            {
                Debug.Log($"{Tag} disabled (no bridgeprobe flag file)");
                return;
            }
            new GameObject("BridgeProbe").AddComponent<BridgeProbe>();
        }

        void Start()
        {
            _thread = new Thread(Serve) { IsBackground = true, Name = "BridgeProbe" };
            _thread.Start();
        }

        void Serve()
        {
            TcpListener listener = null;
            try
            {
                listener = new TcpListener(IPAddress.Any, Port);
                listener.Start();
                Debug.Log($"{Tag} listening on {Port}");
                while (_run)
                {
                    using var client = listener.AcceptTcpClient();
                    client.NoDelay = true;
                    Debug.Log($"{Tag} client connected {client.Client.RemoteEndPoint}");
                    using var stream = client.GetStream();
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                    string line;
                    while (_run && (line = reader.ReadLine()) != null)
                    {
                        Interlocked.Add(ref _bytes, line.Length + 1);
                        int i = line.IndexOf("\"ts\":", StringComparison.Ordinal);
                        if (i < 0) { Interlocked.Increment(ref _bad); continue; }
                        int j = i + 5, k = j;
                        while (k < line.Length && (char.IsDigit(line[k]) || line[k] == '.' || line[k] == '-' || line[k] == 'e' || line[k] == 'E' || line[k] == '+')) k++;
                        Interlocked.Increment(ref _frames);
                        writer.WriteLine("ack " + line.Substring(j, k - j));
                    }
                    Debug.Log($"{Tag} client disconnected");
                }
            }
            catch (Exception e) { if (_run) Debug.Log($"{Tag} ERROR {e.GetType().Name}: {e.Message}"); }
            finally { listener?.Stop(); }
        }

        void Update()
        {
            if (Time.unscaledTime < _nextLog) return;
            _nextLog = Time.unscaledTime + 2f;
            int f = Interlocked.Exchange(ref _frames, 0);
            long b = Interlocked.Exchange(ref _bytes, 0);
            if (f > 0 || _bad > 0) Debug.Log($"{Tag} fps={f / 2f:0.0} kbps={b * 8 / 2000f:0.0} bad={_bad}");
        }

        void OnDestroy() { _run = false; }
    }
}
