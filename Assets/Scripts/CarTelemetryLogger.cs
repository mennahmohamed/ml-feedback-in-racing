using UnityEngine;
using System.IO;
using System.Collections;
using UnityEngine.UI;
using WebSocketSharp;

public class CarTelemetryLogger : MonoBehaviour
{

    private Drive driveScript;
    

    [Header("UI Elements")]
    private GameObject feedbackPanel;
    private Text feedbackText;
    private Image robotIcon;
    private Image speechBubble;
    public float feedbackDisplayTime = 3.0f;
    
    [Header("Custom Icon")]
    public Sprite customRobotSprite;
    
    [Header("Feedback Delay")]
    public float gameStartDelay = 15.0f;
    private float gameStartTime;
    private bool feedbackEnabled = false;
    

    private float previousSpeed = 0f;
    private float acceleration = 0f;
    private string filePath;
    

    [Header("Event Detection")]
    public float detectionInterval = 0.5f;
    public bool autoDetectEvents = true;
    private float detectionTimer = 0f;
    private float eventCooldown = 0f;
    private float eventCooldownDuration = 15.0f;
    private WebSocket ws;
    
    private Coroutine fadeCoroutine;
    
    private readonly string[] eventNames = new string[] { 
        "RoughCornerEntry",  
        "AcceleratingTooEarly",  
        "BrakingTooLate"
    };

    void Start()
    {

        gameStartTime = Time.time;

        driveScript = GetComponent<Drive>();
      
        filePath = Path.Combine(Application.dataPath, "telemetry_dataset.csv");
        if (!File.Exists(filePath))
        {
            File.WriteAllText(filePath, "Speed,Acceleration,Steering,Brake,Event\n");
        }

        ws = new WebSocket("ws://localhost:8080");
        ws.Connect();

        ws.OnOpen += (sender, e) => Debug.Log("WebSocket connected");
        ws.OnError += (sender, e) => Debug.LogError("WebSocket error: " + e.Message);
        ws.OnClose += (sender, e) => Debug.Log("WebSocket closed");

        CreateFeedbackUI();
    }

    void CreateFeedbackUI()
    {

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("Canvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
        }

        feedbackPanel = new GameObject("FeedbackPanel");
        feedbackPanel.transform.SetParent(canvas.transform, false);
        
        RectTransform panelRect = feedbackPanel.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 1f);  
        panelRect.anchorMax = new Vector2(0.5f, 1f);
        panelRect.pivot = new Vector2(0.5f, 1f);  
        panelRect.anchoredPosition = new Vector2(0f, -30f);  
        panelRect.sizeDelta = new Vector2(400f, 100f);     


        GameObject bubbleObj = new GameObject("SpeechBubble");
        bubbleObj.transform.SetParent(feedbackPanel.transform, false);
        
        speechBubble = bubbleObj.AddComponent<Image>();
        speechBubble.color = new Color(0.2f, 0.2f, 0.3f, 0.9f);
        speechBubble.sprite = CreateRoundedRectSprite();
        
        RectTransform bubbleRect = bubbleObj.GetComponent<RectTransform>();
        bubbleRect.anchorMin = Vector2.zero;
        bubbleRect.anchorMax = Vector2.one;
        bubbleRect.offsetMin = new Vector2(70f, 0f);  
        bubbleRect.offsetMax = Vector2.zero;

       
        GameObject iconObj = new GameObject("RobotIcon");
        iconObj.transform.SetParent(feedbackPanel.transform, false);
        
        robotIcon = iconObj.AddComponent<Image>();
        
     
        Sprite loadedSprite = Resources.Load<Sprite>("UI/RobotIcon");
        if (loadedSprite != null)
        {
            Debug.Log("Successfully loaded custom robot icon");
            robotIcon.sprite = loadedSprite;
        }
        else
        {
            Debug.LogWarning("Could not load custom robot icon from Resources/UI/RobotIcon - using default generated robot");

            loadedSprite = Resources.Load<Sprite>("RobotIcon");
            if (loadedSprite != null)
            {
                Debug.Log("Found robot icon in Resources root folder");
                robotIcon.sprite = loadedSprite;
            }
            else
            {
                Debug.Log("Creating default robot sprite");
                robotIcon.sprite = CreateRobotSprite();
            }
        }
        
        robotIcon.color = Color.white;
        
        RectTransform iconRect = iconObj.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = new Vector2(10f, 0f);  
        iconRect.sizeDelta = new Vector2(180f, 180f);    


        GameObject textObj = new GameObject("FeedbackText");
        textObj.transform.SetParent(bubbleObj.transform, false);
        
        feedbackText = textObj.AddComponent<Text>();
        

        Font orbitronFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (orbitronFont == null)
        {
            
            orbitronFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            Debug.LogWarning("Orbitron font not found, using Arial as fallback");
        }
        
        feedbackText.font = orbitronFont;
        feedbackText.fontSize = 32;                
        feedbackText.fontStyle = FontStyle.Bold;     
        feedbackText.color = Color.white;
        feedbackText.alignment = TextAnchor.MiddleCenter;
        feedbackText.text = "";
        
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(15f, 10f);  
        textRect.offsetMax = new Vector2(-15f, -10f);

        SetPanelVisibility(false);
        
        Debug.Log("Feedback UI created successfully!");
    }

    Sprite CreateRoundedRectSprite()
    {
        Texture2D texture = new Texture2D(100, 60);
        Color[] pixels = new Color[texture.width * texture.height];
        
        for (int y = 0; y < texture.height; y++)
        {
            for (int x = 0; x < texture.width; x++)
            {
                float cornerRadius = 10f;
                bool isInside = true;
                
                if (x < cornerRadius && y < cornerRadius)
                    isInside = Vector2.Distance(new Vector2(x, y), new Vector2(cornerRadius, cornerRadius)) <= cornerRadius;
                else if (x >= texture.width - cornerRadius && y < cornerRadius)
                    isInside = Vector2.Distance(new Vector2(x, y), new Vector2(texture.width - cornerRadius, cornerRadius)) <= cornerRadius;
                else if (x < cornerRadius && y >= texture.height - cornerRadius)
                    isInside = Vector2.Distance(new Vector2(x, y), new Vector2(cornerRadius, texture.height - cornerRadius)) <= cornerRadius;
                else if (x >= texture.width - cornerRadius && y >= texture.height - cornerRadius)
                    isInside = Vector2.Distance(new Vector2(x, y), new Vector2(texture.width - cornerRadius, texture.height - cornerRadius)) <= cornerRadius;
                
                pixels[y * texture.width + x] = isInside ? Color.white : Color.clear;
            }
        }
        
        texture.SetPixels(pixels);
        texture.Apply();
        
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
    }

    // robot icon sprite
    Sprite CreateRobotSprite()
    {
        Texture2D texture = new Texture2D(50, 50);
        Color[] pixels = new Color[texture.width * texture.height];

        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.clear;
        
        Color robotColor = new Color(0.8f, 0.8f, 0.9f, 1f);

        Vector2 center = new Vector2(25, 35);
        float headRadius = 8f;
        
        for (int y = 15; y < 35; y++)
        {
            for (int x = 18; x < 32; x++)
            {
                pixels[y * texture.width + x] = robotColor;
            }
        }

        for (int y = 0; y < texture.height; y++)
        {
            for (int x = 0; x < texture.width; x++)
            {
                if (Vector2.Distance(new Vector2(x, y), center) <= headRadius)
                {
                    pixels[y * texture.width + x] = robotColor;
                }
            }
        }
        
        pixels[38 * texture.width + 22] = Color.black;
        pixels[38 * texture.width + 28] = Color.black;
        
        for (int y = 43; y < 48; y++)
        {
            pixels[y * texture.width + 25] = robotColor;
        }
        
        texture.SetPixels(pixels);
        texture.Apply();
        
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
    }

    void SetPanelVisibility(bool visible)
    {
        if (feedbackPanel != null)
        {
            feedbackPanel.SetActive(visible);
        }
    }

    void Update()
    {
        if (driveScript == null) return;
        
        if (!feedbackEnabled && Time.time >= gameStartTime + gameStartDelay)
        {
            feedbackEnabled = true;
            Debug.Log("Feedback system enabled after " + gameStartDelay + " seconds");
        }
        
        float currentSpeed = driveScript.currentSpeed;
        float deltaTime = Time.deltaTime;
        

        acceleration = (currentSpeed - previousSpeed) / deltaTime;
        previousSpeed = currentSpeed;
        
        float accelInput = Input.GetAxis("Vertical");
        float steerInput = Input.GetAxis("Horizontal");
        float brakeInput = Input.GetAxis("Jump");
        
        if (feedbackEnabled)
        {
            if (Input.GetKeyDown(KeyCode.B))
            {
                LogTelemetry(currentSpeed, acceleration, steerInput, brakeInput, "BrakingTooLate");
                DisplayFeedback("BrakingTooLate");
            }
            else if (Input.GetKeyDown(KeyCode.A))
            {
                LogTelemetry(currentSpeed, acceleration, steerInput, brakeInput, "AcceleratingTooEarly");
                DisplayFeedback("AcceleratingTooEarly");
            }
            else if (Input.GetKeyDown(KeyCode.R))
            {
                LogTelemetry(currentSpeed, acceleration, steerInput, brakeInput, "RoughCornerEntry");
                DisplayFeedback("RoughCornerEntry");
            }
            
            if (autoDetectEvents)
            {
                detectionTimer += Time.deltaTime;
                eventCooldown -= Time.deltaTime;
                
                if (detectionTimer >= detectionInterval && eventCooldown <= 0)
                {
                    DetectDrivingEvent(currentSpeed, acceleration, steerInput, brakeInput);
                    detectionTimer = 0f;
                }
            }
        }
    }
    
    void DetectDrivingEvent(float speed, float accel, float steer, float brake)
    {
        if (!feedbackEnabled) return;
        
        if (Mathf.Abs(steer) >= 0.7f)
        {
            LogTelemetry(speed, accel, steer, brake, "RoughCornerEntry");
            DisplayFeedback("RoughCornerEntry");
            eventCooldown = eventCooldownDuration;
            return;
        }
        
        double[] features = new double[4];
        features[0] = speed;      
        features[1] = accel;     
        features[2] = steer;       
        features[3] = brake;  
        
        int prediction = DecisionTreeModel.Predict(features);
        
        if (prediction >= 0 && prediction < eventNames.Length)
        {
            string eventName = eventNames[prediction];
            LogTelemetry(speed, accel, steer, brake, eventName);
            DisplayFeedback(eventName);
            eventCooldown = eventCooldownDuration;
        }
        else
        {
            Debug.LogWarning("Unknown prediction index: " + prediction);
        }
    }

    void LogTelemetry(float speed, float accel, float steer, float brake, string eventLabel)
    {
        string line = $"{speed:F2},{accel:F2},{steer:F2},{brake:F2},{eventLabel}";
        File.AppendAllText(filePath, line + "\n");
        Debug.Log($"Logged: {line}");

        // Send JSON to WebSocket server
        TelemetryData data = new TelemetryData
        {
            speed = speed,
            acceleration = accel,
            steering = steer,
            brake = brake,
            @event = eventLabel,
            timestamp = System.DateTime.UtcNow.ToString("o") // ISO 8601 format
        };

        string json = JsonUtility.ToJson(data);
        if (ws != null && ws.IsAlive)
        {
            ws.Send(json);
        }
        Debug.Log("Sending JSON: " + json);
    }

    [System.Serializable]
    public class TelemetryData
    {
        public float speed;
        public float acceleration;
        public float steering;
        public float brake;
        public string @event;
        public string timestamp;
    }

    void OnDestroy()
    {
        if (ws != null && ws.IsAlive)
        {
            ws.Close();
        }

        if (feedbackPanel != null)
        {
            DestroyImmediate(feedbackPanel);
        }
    }
    
    void DisplayFeedback(string eventName)
    {
        if (!feedbackEnabled || feedbackText == null) return;

        string message = "";
        Color bubbleColor = new Color(0.2f, 0.2f, 0.3f, 0.9f);
        
        switch (eventName)
        {
            case "BrakingTooLate":
                message = "Brake earlier before corners!";
                feedbackText.color = Color.white;
                bubbleColor = new Color(0.8f, 0.2f, 0.2f, 0.9f); // Red bubble
                break;
                
            case "AcceleratingTooEarly":
                message = "Ease off throttle.";
                feedbackText.color = Color.black;
                bubbleColor = new Color(1f, 0.8f, 0.2f, 0.9f); // Yellow bubble
                break;
                
            case "RoughCornerEntry":
                message = "Steer Smoother!";
                feedbackText.color = Color.white;
                bubbleColor = new Color(1f, 0.5f, 0f, 0.9f); // Orange bubble
                break;
                
            default:
                message = $"Detected: {eventName}";
                feedbackText.color = Color.white;
                bubbleColor = new Color(0.2f, 0.2f, 0.3f, 0.9f); // Default blue-gray
                break;
        }

        if (speechBubble != null)
        {
            speechBubble.color = bubbleColor;
        }
    
        feedbackText.text = message;
        SetPanelVisibility(true);
    
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }
        
        fadeCoroutine = StartCoroutine(FadeOutFeedback());
    }
    
    IEnumerator FadeOutFeedback()
    {
        yield return new WaitForSeconds(feedbackDisplayTime);
        
        float fadeTime = 0.5f;
        float elapsedTime = 0f;
        
        CanvasGroup canvasGroup = feedbackPanel.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = feedbackPanel.AddComponent<CanvasGroup>();
        }
        
        while (elapsedTime < fadeTime)
        {
            elapsedTime += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsedTime / fadeTime);
            canvasGroup.alpha = alpha;
            yield return null;
        }
        
        SetPanelVisibility(false);
        canvasGroup.alpha = 1f;
        feedbackText.text = "";
    }
}

public class DecisionTreeModel 
{
    public static int Predict(double[] features) 
    {
        // features[0] = Speed
        // features[1] = Acceleration
        // features[2] = Steering
        // features[3] = Brake (0 or 1)

        if (features[3] == 1) // Brake is pressed
        {
            if (features[2] <= -0.02) {
                if (features[2] <= -0.17) {
                    if (features[0] <= 38.08) {
                        if (features[1] <= 11.80) {
                            return 2; 
                        } else {
                            return 1; 
                        }
                    } else {
                        if (features[2] <= -0.35) {
                            return 0; 
                        } else {
                            return 2; 
                        }
                    }
                } else {
                    if (features[0] > 50.25) {
                        return 2;
                    } else {
                        return 0;
                    }
                }
            } else {
                if (features[0] <= 39.92) {
                    if (features[1] > 3.05 && features[1] <= 8.08) {
                        return 2; 
                    } else {
                        return 1; 
                    }
                } else {
                    if (features[1] <= 3.05) {
                        return 1;
                    } else {
                        return 2;
                    }
                }
            }
        }
        else // Brake is NOT pressed
        {
            if (features[2] <= -0.02) {
                if (features[2] <= -0.17) {
                    if (features[0] <= 0.015) {
                        return 0; 
                    } else {
                        if (features[0] <= 38.08) {
                            if (features[1] <= 11.80) {
                                return 0; 
                            } else {
                                return 1;
                            }
                        } else {
                            if (features[2] <= -0.35) {
                                return 0;
                            } else {
                                return 0;
                            }
                        }
                    }
                } else {
                    if (features[0] <= 50.25) {
                        if (features[0] <= 28.66) {
                            if (features[2] <= -0.065) {
                                return 0;
                            } else {
                                return 1;
                            }
                        } else {
                            return 0;
                        }
                    } else {
                        return 0;
                    }
                }
            } else {
                if (features[0] <= 0.035) {
                    return 1;
                } else {
                    if (features[0] <= 39.92) {
                        if (features[0] <= 23.58) {
                            if (features[0] <= 0.045) {
                                return 1;
                            } else {
                                return 0;
                            }
                        } else {
                            if (features[0] <= 24.66) {
                                return 1;
                            } else {
                                return 0; 
                            }
                        }
                    } else {
                        if (features[1] <= 3.05) {
                            if (features[0] <= 49.33) {
                                return 1; 
                            } else {
                                return 0; 
                            }
                        } else {
                            if (features[1] <= 8.08) {
                                return 0; 
                            } else {
                                return 1; 
                            }
                        }
                    }
                }
            }
        }
    }
}