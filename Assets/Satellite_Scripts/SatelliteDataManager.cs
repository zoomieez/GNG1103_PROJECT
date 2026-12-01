using UnityEngine;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Text;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using System.Collections;
using System.Collections.Concurrent;

public class SatelliteDataManager : MonoBehaviour
{
    public enum InputMode
    {
        FilePlayback,
        TCP,
        WebSocket
    }

    [Header("Data Source")]
    public InputMode inputMode = InputMode.FilePlayback;

    [Header("File Playback")]
    public string fileName = "sample_vr_frames.ndjson";
    public float playbackDuration = 420f;

    [Range(0.25f, 4f)]
    public float playbackSpeed = 1f;

    [Header("TCP Settings")]
    public string tcpHost = "127.0.0.1";
    public int tcpPort = 8765;

    [Header("WebSocket Settings")]
    public string webSocketURL = "ws://127.0.0.1:8766";

    [Header("Error Handling")]
    public float staleThreshold = 2f;
    public float reconnectDelay = 2f;
    public float quaternionTolerance = 0.01f;

    [Header("Testing")]
    public bool simulateDataLoss = false;
    public bool logAcceptedFrames = false;

    [Header("Network Diagnostics")]
    public string connectionStatus = "NOT CONNECTED";
    public string networkError = "";
    public bool networkConnected;
    public int successfulConnections;
    public int reconnectionCount;
    public int connectionFailures;

    [Header("Runtime Diagnostics")]
    public string dataStatus = "WAITING";
    public int acceptedFrames;
    public int rejectedFrames;
    public int droppedFrames;
    public int lastSequence = -1;
    public float dataAge;
    public bool isStale;
    public bool playbackFinished;
    public string lastError;
    public string missionTime;
    public float altitudeKm;
    public float latitude;
    public float longitude;

    public JObject LatestFrame { get; private set; }

    public event Action<JObject> OnValidFrame;

    private float lastValidTime;
    private double lastMissionTime = -1;

    private CancellationTokenSource cancellation;

    private readonly ConcurrentQueue<string>
        incomingMessages =
        new ConcurrentQueue<string>();

    private readonly ConcurrentQueue<Action>
        networkEvents =
        new ConcurrentQueue<Action>();

    // ==========================================
    // NETWORK CONNECTION REPORTING
    // ==========================================

    void ReportConnecting()
    {
        networkEvents.Enqueue(() =>
        {
            if (playbackFinished)
                return;

            networkConnected = false;

            connectionStatus =
                connectionFailures > 0 ||
                successfulConnections > 0
                ? "RECONNECTING"
                : "CONNECTING";
        });
    }

    void ReportConnected()
    {
        networkEvents.Enqueue(() =>
        {
            if (playbackFinished)
                return;

            if (successfulConnections > 0)
                reconnectionCount++;

            successfulConnections++;

            networkConnected = true;
            connectionStatus = "CONNECTED";
            networkError = "";

            Debug.Log("Telemetry network connected.");
        });
    }

    void ReportDisconnected(string reason)
    {
        networkEvents.Enqueue(() =>
        {
            networkConnected = false;

            if (playbackFinished)
            {
                connectionStatus = "COMPLETE";
                return;
            }

            connectionFailures++;

            connectionStatus = "DISCONNECTED";

            networkError = reason;
            lastError = reason;

            Debug.LogWarning(reason);
        });
    }

    // ==========================================
    // INITIALIZATION
    // ==========================================

    void Start()
    {
        lastValidTime = Time.realtimeSinceStartup;

        cancellation = new CancellationTokenSource();

        switch (inputMode)
        {
            case InputMode.FilePlayback:

                connectionStatus = "FILE PLAYBACK";

                StartCoroutine(PlayFile());

                break;

            case InputMode.TCP:

                connectionStatus = "CONNECTING";

                _ = RunTCP(cancellation.Token);

                break;

            case InputMode.WebSocket:

                connectionStatus = "CONNECTING";

                _ = RunWebSocket(cancellation.Token);

                break;
        }
    }

    // ==========================================
    // RUNTIME UPDATE
    // ==========================================

    void Update()
    {
        // Process network events on Unity's main thread.
        while (networkEvents.TryDequeue(
            out Action action))
        {
            action.Invoke();
        }

        // Limit processing per rendered frame.
        for (int i = 0; i < 200; i++)
        {
            if (!incomingMessages.TryDequeue(
                out string message))
            {
                break;
            }

            if (!simulateDataLoss)
            {
                ProcessMessage(message);
            }
        }

        dataAge =
            Time.realtimeSinceStartup -
            lastValidTime;

        bool wasStale = isStale;

        bool live =
            inputMode != InputMode.FilePlayback;

        isStale =
            !playbackFinished &&
            dataAge > staleThreshold;

        if (playbackFinished)
        {
            dataStatus = live
                ? "MISSION COMPLETE"
                : "PLAYBACK COMPLETE";

            if (live)
            {
                connectionStatus = "COMPLETE";
                networkConnected = false;
                networkError = "";
            }
        }
        else if (live && !networkConnected)
        {
            dataStatus = connectionStatus;
        }
        else if (isStale)
        {
            dataStatus = "STALE";
        }
        else if (LatestFrame == null)
        {
            dataStatus = "WAITING";
        }
        else
        {
            dataStatus = "LIVE";
        }

        if (isStale && !wasStale)
        {
            Debug.LogWarning(
                "WARNING: Satellite telemetry is stale!"
            );
        }

        if (!isStale &&
            wasStale &&
            !playbackFinished)
        {
            Debug.Log(
                "Satellite telemetry recovered."
            );
        }
    }

    // ==========================================
    // FILE PLAYBACK
    // ==========================================

    IEnumerator PlayFile()
    {
        string path = Path.Combine(
            Application.streamingAssetsPath,
            fileName
        );

        if (!File.Exists(path))
        {
            Debug.LogError(
                "Telemetry file not found: " + path
            );

            yield break;
        }

        string[] lines = File.ReadAllLines(path);

        int stateCount = 0;

        foreach (string line in lines)
        {
            try
            {
                JObject message = JObject.Parse(line);

                if ((string)message["type"] == "state")
                    stateCount++;
            }
            catch
            {
                // Malformed lines will be rejected
                // during playback.
            }
        }

        float interval =
            playbackDuration /
            Mathf.Max(1, stateCount - 1);

        Debug.Log(
            "Telemetry playback started. Frames: " +
            stateCount +
            " | Interval: " +
            interval.ToString("F3") +
            " seconds"
        );

        foreach (string line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            bool isHello = false;

            try
            {
                JObject message = JObject.Parse(line);

                isHello =
                    (string)message["type"] == "hello";
            }
            catch
            {
                // Let the validator handle this.
            }

            if (!simulateDataLoss)
                ProcessMessage(line);

            if (!isHello)
            {
                float elapsed = 0f;

                while (elapsed < interval)
                {
                    yield return null;

                    elapsed +=
                        Time.unscaledDeltaTime *
                        Mathf.Clamp(
                            playbackSpeed,
                            0.25f,
                            4f
                        );
                }
            }
        }

        playbackFinished = true;

        Debug.Log("Telemetry playback complete.");
    }

    // ==========================================
    // TCP CONNECTION
    // ==========================================

    async Task RunTCP(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            ReportConnecting();

            try
            {
                using (TcpClient client = new TcpClient())
                {
                    using (token.Register(
                        () => client.Close()))
                    {
                        await client.ConnectAsync(
                            tcpHost,
                            tcpPort
                        );

                        ReportConnected();

                        using (StreamReader reader =
                            new StreamReader(
                                client.GetStream()))
                        {
                            while (
                                !token.IsCancellationRequested)
                            {
                                string line =
                                    await reader.ReadLineAsync();

                                if (line == null)
                                    break;

                                incomingMessages.Enqueue(line);
                            }
                        }
                    }
                }

                if (!token.IsCancellationRequested)
                {
                    ReportDisconnected(
                        "TCP connection closed by server."
                    );
                }
            }
            catch (Exception e)
            {
                if (!token.IsCancellationRequested)
                {
                    ReportDisconnected(
                        "TCP connection error: " +
                        e.Message
                    );
                }
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(
                        reconnectDelay
                    ),
                    token
                );
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    // ==========================================
    // WEBSOCKET CONNECTION
    // ==========================================

    async Task RunWebSocket(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            ReportConnecting();

            try
            {
                using (ClientWebSocket socket =
                    new ClientWebSocket())
                {
                    await socket.ConnectAsync(
                        new Uri(webSocketURL),
                        token
                    );

                    ReportConnected();

                    byte[] buffer = new byte[8192];

                    while (
                        socket.State ==
                            WebSocketState.Open &&
                        !token.IsCancellationRequested)
                    {
                        using (MemoryStream message =
                            new MemoryStream())
                        {
                            WebSocketReceiveResult result;

                            do
                            {
                                result =
                                    await socket.ReceiveAsync(
                                        new ArraySegment<byte>(
                                            buffer
                                        ),
                                        token
                                    );

                                if (result.MessageType ==
                                    WebSocketMessageType.Close)
                                {
                                    break;
                                }

                                message.Write(
                                    buffer,
                                    0,
                                    result.Count
                                );

                                if (message.Length > 1048576)
                                {
                                    throw new Exception(
                                        "Message too large."
                                    );
                                }
                            }
                            while (!result.EndOfMessage);

                            if (result.MessageType ==
                                WebSocketMessageType.Close)
                            {
                                break;
                            }

                            if (result.MessageType !=
                                WebSocketMessageType.Text)
                            {
                                continue;
                            }

                            string received =
                                Encoding.UTF8.GetString(
                                    message.ToArray()
                                );

                            string[] lines =
                                received.Split('\n');

                            foreach (string line in lines)
                            {
                                if (!string.IsNullOrWhiteSpace(
                                    line))
                                {
                                    incomingMessages.Enqueue(
                                        line.Trim()
                                    );
                                }
                            }
                        }
                    }
                }

                if (!token.IsCancellationRequested)
                {
                    ReportDisconnected(
                        "WebSocket connection closed by server."
                    );
                }
            }
            catch (Exception e)
            {
                if (!token.IsCancellationRequested)
                {
                    ReportDisconnected(
                        "WebSocket connection error: " +
                        e.Message
                    );
                }
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(
                        reconnectDelay
                    ),
                    token
                );
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    // ==========================================
    // TELEMETRY PROCESSING AND VALIDATION
    // ==========================================

    public void ProcessMessage(string json)
    {
        try
        {
            JObject frame;

            using (StringReader textReader =
                new StringReader(json))
            using (Newtonsoft.Json.JsonTextReader reader =
                new Newtonsoft.Json.JsonTextReader(
                    textReader))
            {
                reader.DateParseHandling =
                    Newtonsoft.Json.DateParseHandling.None;

                frame = JObject.Load(reader);
            }

            string type = ReadString(frame, "type");

            if (ReadString(frame, "schema") != "smo-vr/1")
            {
                throw new Exception(
                    "Unsupported schema."
                );
            }

            // Handshake message.
            if (type == "hello")
            {
                Debug.Log(
                    "Telemetry handshake received."
                );

                return;
            }

            // Network mission completion message.
            if (type == "complete")
            {
                if (inputMode == InputMode.FilePlayback)
                {
                    throw new Exception(
                        "Unexpected network completion message."
                    );
                }

                JToken finalSequenceToken =
                    frame["final_seq"];

                if (finalSequenceToken == null ||
                    finalSequenceToken.Type !=
                        JTokenType.Integer)
                {
                    throw new Exception(
                        "Invalid final sequence number."
                    );
                }

                int finalSequence =
                    finalSequenceToken.Value<int>();

                if (LatestFrame == null ||
                    finalSequence != lastSequence)
                {
                    throw new Exception(
                        "Completion does not match final accepted frame."
                    );
                }

                playbackFinished = true;

                connectionStatus = "COMPLETE";
                networkConnected = false;
                networkError = "";

                Debug.Log(
                    "Live mission transmission complete."
                );

                cancellation?.Cancel();

                return;
            }

            // Prevent further live state updates
            // after mission completion.
            if (playbackFinished &&
                inputMode != InputMode.FilePlayback)
            {
                throw new Exception(
                    "State received after mission completion."
                );
            }

            if (type != "state")
            {
                throw new Exception(
                    "Unknown message type."
                );
            }

            // ======================================
            // SEQUENCE VALIDATION
            // ======================================

            JToken sequenceToken = frame["seq"];

            if (sequenceToken == null ||
                sequenceToken.Type != JTokenType.Integer)
            {
                throw new Exception(
                    "Invalid sequence number."
                );
            }

            int sequence =
                sequenceToken.Value<int>();

            if (sequence < 0 ||
                sequence <= lastSequence)
            {
                throw new Exception(
                    "Duplicate or outdated sequence."
                );
            }

            // ======================================
            // TIMESTAMP VALIDATION
            // ======================================

            double met = ReadNumber(
                frame,
                "met_s"
            );

            if (met < 0 ||
                met <= lastMissionTime)
            {
                throw new Exception(
                    "Invalid or outdated mission time."
                );
            }

            string timestamp = ReadString(
                frame,
                "sim_time"
            );

            if (!DateTimeOffset.TryParse(
                timestamp,
                out _))
            {
                throw new Exception(
                    "Invalid timestamp."
                );
            }

            // ======================================
            // ORBITAL POSITION AND VELOCITY
            // ======================================

            double[] position = ReadArray(
                frame,
                "orbit.pos_eci_km",
                3
            );

            ReadArray(
                frame,
                "orbit.vel_eci_km_s",
                3
            );

            double lat = ReadNumber(
                frame,
                "orbit.lat_deg"
            );

            double lon = ReadNumber(
                frame,
                "orbit.lon_deg"
            );

            double alt = ReadNumber(
                frame,
                "orbit.alt_km"
            );

            double earthRadius = ReadNumber(
                frame,
                "earth.radius_km"
            );

            if (lat < -90 ||
                lat > 90 ||
                lon < -180 ||
                lon > 180 ||
                alt < 0 ||
                earthRadius <= 0)
            {
                throw new Exception(
                    "Invalid orbital coordinates."
                );
            }

            double radius = Math.Sqrt(
                position[0] * position[0] +
                position[1] * position[1] +
                position[2] * position[2]
            );

            if (Math.Abs(
                radius - earthRadius - alt) > 1.0)
            {
                throw new Exception(
                    "Inconsistent altitude and position."
                );
            }

            // ======================================
            // SATELLITE ATTITUDE
            // ======================================

            double[] q = ReadArray(
                frame,
                "attitude.q_body_to_eci",
                4
            );

            double magnitude = Math.Sqrt(
                q[0] * q[0] +
                q[1] * q[1] +
                q[2] * q[2] +
                q[3] * q[3]
            );

            if (Math.Abs(magnitude - 1.0) >
                quaternionTolerance)
            {
                throw new Exception(
                    "Invalid attitude quaternion."
                );
            }

            ReadArray(
                frame,
                "attitude.rate_body_deg_s",
                3
            );

            ReadString(
                frame,
                "attitude.aocs_mode"
            );

            ReadString(
                frame,
                "attitude.pointing"
            );

            // ======================================
            // SUN AND EARTH
            // ======================================

            ReadUnitVector(
                frame,
                "sun.dir_eci"
            );

            ReadUnitVector(
                frame,
                "sun.dir_body"
            );

            ReadUnitVector(
                frame,
                "earth.dir_body"
            );

            ReadBoolean(
                frame,
                "sun.in_eclipse"
            );

            ValidateFraction(
                frame,
                "sun.sun_fraction"
            );

            ReadNumber(
                frame,
                "earth.gmst_deg"
            );

            // ======================================
            // SATELLITE DEPLOYMENT
            // ======================================

            ValidateFraction(
                frame,
                "deploy.wing_py.fraction"
            );

            ValidateFraction(
                frame,
                "deploy.wing_my.fraction"
            );

            ReadString(
                frame,
                "deploy.wing_py.state"
            );

            ReadString(
                frame,
                "deploy.wing_my.state"
            );

            ReadNumber(
                frame,
                "deploy.sada_angle_deg"
            );

            ReadString(
                frame,
                "deploy.antenna.state"
            );

            ReadString(
                frame,
                "deploy.antenna.sensor"
            );

            ReadBoolean(
                frame,
                "deploy.antenna.deployed"
            );

            // ======================================
            // MISSION INFORMATION
            // ======================================

            ReadString(
                frame,
                "mission.sc_mode"
            );

            ReadString(
                frame,
                "mission.phase"
            );

            ReadString(
                frame,
                "mission.ground_station"
            );

            ReadBoolean(
                frame,
                "mission.in_contact"
            );

            // ======================================
            // FRAME PASSED ALL VALIDATION
            // ======================================

            if (lastSequence >= 0 &&
                sequence > lastSequence + 1)
            {
                droppedFrames +=
                    sequence - lastSequence - 1;
            }

            LatestFrame = frame;

            lastSequence = sequence;
            lastMissionTime = met;

            acceptedFrames++;

            lastValidTime =
                Time.realtimeSinceStartup;

            missionTime = timestamp;

            altitudeKm = (float)alt;
            latitude = (float)lat;
            longitude = (float)lon;

            if (logAcceptedFrames)
            {
                Debug.Log(
                    "Accepted frame " + sequence +
                    " | Altitude: " + altitudeKm +
                    " km"
                );
            }
        }
        catch (Exception e)
        {
            rejectedFrames++;

            lastError = e.Message;

            Debug.LogWarning(
                "Telemetry rejected: " + e.Message
            );

            return;
        }

        // Notify other scripts only after validation.
        OnValidFrame?.Invoke(LatestFrame);
    }

    // ==========================================
    // VALIDATION HELPER FUNCTIONS
    // ==========================================

    double ReadNumber(
        JObject frame,
        string path)
    {
        JToken token = frame.SelectToken(path);

        if (token == null ||
            (token.Type != JTokenType.Float &&
             token.Type != JTokenType.Integer))
        {
            throw new Exception(
                "Missing or invalid number: " + path
            );
        }

        double value = token.Value<double>();

        if (double.IsNaN(value) ||
            double.IsInfinity(value))
        {
            throw new Exception(
                "Non-finite number: " + path
            );
        }

        return value;
    }

    double[] ReadArray(
        JObject frame,
        string path,
        int expectedLength)
    {
        JArray array =
            frame.SelectToken(path) as JArray;

        if (array == null ||
            array.Count != expectedLength)
        {
            throw new Exception(
                "Invalid array: " + path
            );
        }

        double[] values =
            new double[expectedLength];

        for (int i = 0; i < expectedLength; i++)
        {
            values[i] = ReadNumber(
                frame,
                path + "[" + i + "]"
            );
        }

        return values;
    }

    string ReadString(
        JObject frame,
        string path)
    {
        JToken token = frame.SelectToken(path);

        if (token == null ||
            token.Type != JTokenType.String)
        {
            throw new Exception(
                "Missing or invalid string: " + path
            );
        }

        return token.Value<string>();
    }

    bool ReadBoolean(
        JObject frame,
        string path)
    {
        JToken token = frame.SelectToken(path);

        if (token == null ||
            token.Type != JTokenType.Boolean)
        {
            throw new Exception(
                "Missing or invalid boolean: " + path
            );
        }

        return token.Value<bool>();
    }

    void ValidateFraction(
        JObject frame,
        string path)
    {
        double value = ReadNumber(
            frame,
            path
        );

        if (value < 0 || value > 1)
        {
            throw new Exception(
                "Fraction outside valid range: " +
                path
            );
        }
    }

    void ReadUnitVector(
        JObject frame,
        string path)
    {
        double[] v = ReadArray(
            frame,
            path,
            3
        );

        double magnitude = Math.Sqrt(
            v[0] * v[0] +
            v[1] * v[1] +
            v[2] * v[2]
        );

        if (Math.Abs(magnitude - 1.0) > 0.01)
        {
            throw new Exception(
                "Invalid direction vector: " + path
            );
        }
    }

    // ==========================================
    // CLEANUP
    // ==========================================

    void OnDestroy()
    {
        if (cancellation != null)
        {
            cancellation.Cancel();
            cancellation.Dispose();
        }
    }
}