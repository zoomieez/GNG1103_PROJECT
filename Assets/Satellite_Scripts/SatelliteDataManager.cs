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
    public string webSocketURL =
        "ws://127.0.0.1:8766";

    [Header("Error Handling")]
    public float staleThreshold = 2f;
    public float reconnectDelay = 2f;
    public float quaternionTolerance = 0.01f;

    [Header("Testing")]
    public bool simulateDataLoss = false;
    public bool logAcceptedFrames = false;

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

    private readonly ConcurrentQueue<string>
        networkErrors =
        new ConcurrentQueue<string>();

    void Start()
    {
        lastValidTime = Time.realtimeSinceStartup;

        cancellation = new CancellationTokenSource();

        switch (inputMode)
        {
            case InputMode.FilePlayback:
                StartCoroutine(PlayFile());
                break;

            case InputMode.TCP:
                _ = RunTCP(cancellation.Token);
                break;

            case InputMode.WebSocket:
                _ = RunWebSocket(cancellation.Token);
                break;
        }
    }

    void Update()
    {
        while (networkErrors.TryDequeue(
            out string error))
        {
            lastError = error;
            Debug.LogWarning(error);
        }

        // Limit processing per rendered frame.
        for (int i = 0; i < 200; i++)
        {
            if (!incomingMessages.TryDequeue(
                out string message))
                break;

            if (!simulateDataLoss)
                ProcessMessage(message);
        }

        dataAge =
            Time.realtimeSinceStartup -
            lastValidTime;

        bool wasStale = isStale;

        isStale =
            !playbackFinished &&
            dataAge > staleThreshold;

        if (playbackFinished)
        {
            dataStatus = "PLAYBACK COMPLETE";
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

        if (!isStale && wasStale &&
            !playbackFinished)
        {
            Debug.Log(
                "Satellite telemetry recovered."
            );
        }
    }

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
                    elapsed += Time.unscaledDeltaTime *
                        Mathf.Clamp(playbackSpeed, 0.25f, 4f);
                }
            }
        }

        playbackFinished = true;

        Debug.Log("Telemetry playback complete.");
    }

    async Task RunTCP(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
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

                        using (StreamReader reader =
                            new StreamReader(
                                client.GetStream()))
                        {
                            while (!token.IsCancellationRequested)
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
            }
            catch (Exception e)
            {
                if (!token.IsCancellationRequested)
                {
                    networkErrors.Enqueue(
                        "TCP connection error: " +
                        e.Message
                    );
                }
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(reconnectDelay),
                    token
                );
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    async Task RunWebSocket(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                using (ClientWebSocket socket =
                    new ClientWebSocket())
                {
                    await socket.ConnectAsync(
                        new Uri(webSocketURL),
                        token
                    );

                    byte[] buffer = new byte[8192];

                    while (
                        socket.State == WebSocketState.Open &&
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
                                    break;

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
                                break;

                            if (result.MessageType !=
                                WebSocketMessageType.Text)
                                continue;

                            string received =
                                Encoding.UTF8.GetString(
                                    message.ToArray()
                                );

                            string[] lines =
                                received.Split('\n');

                            foreach (string line in lines)
                            {
                                if (!string.IsNullOrWhiteSpace(line))
                                {
                                    incomingMessages.Enqueue(
                                        line.Trim()
                                    );
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                if (!token.IsCancellationRequested)
                {
                    networkErrors.Enqueue(
                        "WebSocket connection error: " +
                        e.Message
                    );
                }
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(reconnectDelay),
                    token
                );
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public void ProcessMessage(string json)
    {
        try
        {
            JObject frame;

            using (StringReader textReader =
                new StringReader(json))
            using (Newtonsoft.Json.JsonTextReader reader =
                new Newtonsoft.Json.JsonTextReader(textReader))
            {
                reader.DateParseHandling =
                    Newtonsoft.Json.DateParseHandling.None;

                frame = JObject.Load(reader);
            }

            string type = ReadString(frame, "type");

            if (ReadString(frame, "schema") != "smo-vr/1")
                throw new Exception("Unsupported schema.");

            if (type == "hello")
            {
                Debug.Log("Telemetry handshake received.");
                return;
            }

            if (type != "state")
                throw new Exception("Unknown message type.");

            JToken sequenceToken = frame["seq"];

            if (sequenceToken == null ||
                sequenceToken.Type != JTokenType.Integer)
                throw new Exception("Invalid sequence number.");

            int sequence = sequenceToken.Value<int>();

            if (sequence < 0 || sequence <= lastSequence)
                throw new Exception(
                    "Duplicate or outdated sequence."
                );

            double met = ReadNumber(frame, "met_s");

            if (met < 0 || met <= lastMissionTime)
                throw new Exception(
                    "Invalid or outdated mission time."
                );

            string timestamp =
                ReadString(frame, "sim_time");

            if (!DateTimeOffset.TryParse(
                timestamp, out _))
                throw new Exception("Invalid timestamp.");

            // Orbital position and velocity
            double[] position = ReadArray(
                frame, "orbit.pos_eci_km", 3
            );

            ReadArray(
                frame, "orbit.vel_eci_km_s", 3
            );

            double lat = ReadNumber(
                frame, "orbit.lat_deg"
            );

            double lon = ReadNumber(
                frame, "orbit.lon_deg"
            );

            double alt = ReadNumber(
                frame, "orbit.alt_km"
            );

            double earthRadius = ReadNumber(
                frame, "earth.radius_km"
            );

            if (lat < -90 || lat > 90 ||
                lon < -180 || lon > 180 ||
                alt < 0 || earthRadius <= 0)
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

            // Satellite attitude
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

            ReadString(frame, "attitude.aocs_mode");
            ReadString(frame, "attitude.pointing");

            // Sun and Earth
            ReadUnitVector(frame, "sun.dir_eci");
            ReadUnitVector(frame, "sun.dir_body");
            ReadUnitVector(frame, "earth.dir_body");

            ReadBoolean(frame, "sun.in_eclipse");

            ValidateFraction(
                frame, "sun.sun_fraction"
            );

            ReadNumber(frame, "earth.gmst_deg");

            // Deployment
            ValidateFraction(
                frame, "deploy.wing_py.fraction"
            );

            ValidateFraction(
                frame, "deploy.wing_my.fraction"
            );

            ReadString(frame, "deploy.wing_py.state");
            ReadString(frame, "deploy.wing_my.state");

            ReadNumber(
                frame, "deploy.sada_angle_deg"
            );

            ReadString(frame, "deploy.antenna.state");
            ReadString(frame, "deploy.antenna.sensor");

            ReadBoolean(
                frame, "deploy.antenna.deployed"
            );

            // Mission information
            ReadString(frame, "mission.sc_mode");
            ReadString(frame, "mission.phase");
            ReadString(frame, "mission.ground_station");

            ReadBoolean(frame, "mission.in_contact");

            // Frame passed validation.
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

    double ReadNumber(JObject frame, string path)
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

        double[] values = new double[expectedLength];

        for (int i = 0; i < expectedLength; i++)
        {
            values[i] = ReadNumber(
                frame, path + "[" + i + "]"
            );
        }

        return values;
    }

    string ReadString(JObject frame, string path)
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

    bool ReadBoolean(JObject frame, string path)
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
        double value = ReadNumber(frame, path);

        if (value < 0 || value > 1)
        {
            throw new Exception(
                "Fraction outside valid range: " + path
            );
        }
    }

    void ReadUnitVector(JObject frame, string path)
    {
        double[] v = ReadArray(frame, path, 3);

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

    void OnDestroy()
    {
        if (cancellation != null)
        {
            cancellation.Cancel();
            cancellation.Dispose();
        }
    }
}