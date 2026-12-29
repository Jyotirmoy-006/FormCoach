using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using FormCoach.PoseEngine;
using Newtonsoft.Json;

namespace FormCoach.App
{
    public struct BridgeSnapshot
    {
        public bool Connected;
        public bool Receiving;
        public bool BodyPresent;
        public PoseFrame Frame;
        public int PacketCount;
    }

    /// <summary>
    /// Non-blocking TCP NDJSON client for docs/CONTRACT.md port 7777 Sensor Bridge.
    /// Connects to the PC streamer (127.0.0.1:7777 over adb reverse, or LAN IP override)
    /// and validates ok + 33-landmark arrays before mapping to PoseFrame.
    /// </summary>
    public sealed class SensorBridgeClient : IDisposable
    {
        public const int DefaultPort = 7777;
        const int ConnectTimeoutMs = 1500;
        const int ReadTimeoutMs = 1500;
        const int ReconnectDelayMs = 1000;
        const double StaleSeconds = 1.5;

        readonly object _gate = new object();
        readonly string _host;
        readonly int _port;
        readonly Action<string> _log;

        Thread _thread;
        volatile bool _running;
        volatile bool _connected;
        long _lastPacketTicks;
        long _lastValidTicks;
        bool _bodyPresent;
        PoseFrame _latestFrame;
        int _packetCount;

        public string Endpoint => $"{_host}:{_port}";

        public SensorBridgeClient(string host = "127.0.0.1", int port = DefaultPort, Action<string> log = null)
        {
            _host = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            _port = port > 0 ? port : DefaultPort;
            _log = log;
        }

        public static string ResolveHost(string persistentDataPath)
        {
            if (string.IsNullOrEmpty(persistentDataPath)) return "127.0.0.1";
            try
            {
                string path = Path.Combine(persistentDataPath, "bridge_host.txt");
                if (File.Exists(path))
                {
                    string raw = File.ReadAllText(path).Trim();
                    if (!string.IsNullOrEmpty(raw)) return raw;
                }
            }
            catch (Exception) { }
            return "127.0.0.1";
        }

        public void Start()
        {
            if (_running) return;
            _running = true;
            lock (_gate)
            {
                _connected = false;
                _lastPacketTicks = 0;
                _lastValidTicks = 0;
                _bodyPresent = false;
                _latestFrame = null;
                _packetCount = 0;
            }
            _thread = new Thread(WorkerLoop) { IsBackground = true, Name = "SensorBridgeClient" };
            _thread.Start();
            _log?.Invoke($"[BridgeClient] starting -> {Endpoint}");
        }

        public void Stop()
        {
            _running = false;
            _connected = false;
            var t = _thread;
            _thread = null;
            if (t != null && t.IsAlive)
                t.Join(250);
        }

        public void Dispose() => Stop();

        public BridgeSnapshot Poll()
        {
            long now = Stopwatch.GetTimestamp();
            double freq = Stopwatch.Frequency;
            lock (_gate)
            {
                bool hasPacket = _lastPacketTicks > 0 && ((now - _lastPacketTicks) / freq) <= StaleSeconds;
                bool hasValid = _bodyPresent && _latestFrame != null && _lastValidTicks > 0 && ((now - _lastValidTicks) / freq) <= StaleSeconds;
                return new BridgeSnapshot
                {
                    Connected = _connected,
                    Receiving = _connected && hasPacket,
                    BodyPresent = hasValid,
                    Frame = hasValid ? _latestFrame : null,
                    PacketCount = _packetCount
                };
            }
        }

        void WorkerLoop()
        {
            bool loggedOffline = false;
            while (_running)
            {
                TcpClient client = null;
                bool hadPacket = false;
                try
                {
                    client = new TcpClient();
                    var ar = client.BeginConnect(_host, _port, null, null);
                    using (ar.AsyncWaitHandle)
                    {
                        if (!ar.AsyncWaitHandle.WaitOne(ConnectTimeoutMs))
                            throw new TimeoutException("Connect timeout");
                    }
                    client.EndConnect(ar);
                    client.NoDelay = true;
                    client.ReceiveTimeout = ReadTimeoutMs;

                    lock (_gate)
                    {
                        _connected = true;
                        _lastPacketTicks = 0;
                        _bodyPresent = false;
                    }

                    using var stream = client.GetStream();
                    stream.ReadTimeout = ReadTimeoutMs;
                    using var reader = new StreamReader(stream, Encoding.UTF8);

                    string line;
                    while (_running && (line = reader.ReadLine()) != null)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        BridgeMessageDto msg;
                        try { msg = JsonConvert.DeserializeObject<BridgeMessageDto>(line); }
                        catch (Exception) { continue; }
                        if (msg == null) continue;

                        if (!hadPacket)
                        {
                            hadPacket = true;
                            loggedOffline = false;
                            _log?.Invoke($"[BridgeClient] stream active {Endpoint}");
                        }

                        long ticks = Stopwatch.GetTimestamp();
                        PoseFrame validFrame = HasValidLandmarks(msg) ? MediaPipeMapper.ToPoseFrame(msg) : null;
                        lock (_gate)
                        {
                            _lastPacketTicks = ticks;
                            _packetCount++;
                            if (validFrame != null && validFrame.IsValid)
                            {
                                _latestFrame = validFrame;
                                _lastValidTicks = ticks;
                                _bodyPresent = true;
                            }
                            else
                            {
                                _bodyPresent = false;
                            }
                        }
                    }

                    if (_running && (hadPacket || !loggedOffline))
                    {
                        loggedOffline = !hadPacket;
                        _log?.Invoke(hadPacket
                            ? $"[BridgeClient] stream ended {Endpoint}"
                            : $"[BridgeClient] waiting for PC server at {Endpoint}");
                    }
                }
                catch (Exception e)
                {
                    if (_running && (hadPacket || !loggedOffline))
                    {
                        loggedOffline = !hadPacket;
                        _log?.Invoke($"[BridgeClient] waiting on {Endpoint} ({e.GetType().Name})");
                    }
                }
                finally
                {
                    lock (_gate)
                    {
                        _connected = false;
                        _bodyPresent = false;
                    }
                    try { client?.Close(); } catch (Exception) { }
                }

                if (_running) Thread.Sleep(ReconnectDelayMs);
            }
        }

        static bool HasValidLandmarks(BridgeMessageDto msg)
        {
            if (!msg.Ok || msg.World == null || msg.World.Length < 33 || msg.Vis == null || msg.Vis.Length < 33)
                return false;

            var indices = MediaPipeMapper.MediaPipeIndices;
            for (int i = 0; i < indices.Length; i++)
            {
                int mp = indices[i];
                var pt = msg.World[mp];
                float v = msg.Vis[mp];
                if (pt == null || pt.Length < 3)
                    return false;
                if (float.IsNaN(pt[0]) || float.IsNaN(pt[1]) || float.IsNaN(pt[2]) || float.IsNaN(v))
                    return false;
            }
            return true;
        }
    }
}
