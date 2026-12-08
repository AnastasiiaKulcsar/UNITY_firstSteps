using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public sealed class VirtualGoKartBox : MonoBehaviour
{
    private const float FixedStepSeconds = 0.02f;
    private const float TrackScaleX = 6.8f;
    private const float TrackScaleY = 4.4f;
    private const float OuterTrackRadius = 0.96f;
    private const float InnerTrackRadius = 0.62f;
    private const float MaximumSpeed = 7f;
    private const float MotorAcceleration = 13f;
    private const float SteeringDegreesPerSecond = 125f;
    private const float LateralGrip = 8f;

    private Rigidbody2D kartBody;
    private float steeringCommand;
    private float throttleCommand;
    private ulong fixedTickCount;
    private int lapCount;
    private bool hasCrossedStartLine;
    private GUIStyle titleStyle;
    private GUIStyle labelStyle;
    private GUIStyle valueStyle;
    private Texture2D guiPixel;

    private void Awake()
    {
        Time.fixedDeltaTime = FixedStepSeconds;
        BuildCircuit();
        BuildKart();
        BuildStartLine();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            steeringCommand = 0f;
            throttleCommand = 0f;
            return;
        }

        steeringCommand = ReadAxis(keyboard.leftArrowKey, keyboard.rightArrowKey, keyboard.aKey, keyboard.dKey);
        throttleCommand = ReadAxis(keyboard.downArrowKey, keyboard.upArrowKey, keyboard.sKey, keyboard.wKey);

        if (keyboard.rKey.wasPressedThisFrame)
        {
            ResetKart();
        }
    }

    private void FixedUpdate()
    {
        fixedTickCount++;

        Vector2 forward = transform.up;
        Vector2 right = transform.right;
        float forwardSpeed = Vector2.Dot(kartBody.linearVelocity, forward);
        float lateralSpeed = Vector2.Dot(kartBody.linearVelocity, right);

        kartBody.linearVelocity = forward * forwardSpeed
            + right * lateralSpeed * Mathf.Clamp01(1f - LateralGrip * Time.fixedDeltaTime);
        kartBody.AddForce(forward * (throttleCommand * MotorAcceleration), ForceMode2D.Force);

        forwardSpeed = Vector2.Dot(kartBody.linearVelocity, forward);
        if (Mathf.Abs(forwardSpeed) > MaximumSpeed)
        {
            kartBody.linearVelocity = forward * Mathf.Sign(forwardSpeed) * MaximumSpeed
                + right * Vector2.Dot(kartBody.linearVelocity, right);
        }

        float speedForSteering = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 2f);
        float travelDirection = Mathf.Abs(forwardSpeed) < 0.05f ? 0f : Mathf.Sign(forwardSpeed);
        kartBody.MoveRotation(kartBody.rotation
            - steeringCommand * SteeringDegreesPerSecond * speedForSteering
            * travelDirection * Time.fixedDeltaTime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Finish"))
        {
            return;
        }

        if (hasCrossedStartLine)
        {
            lapCount++;
        }
        else
        {
            hasCrossedStartLine = true;
        }
    }

    private void OnGUI()
    {
        EnsureGuiStyles();

        const float panelWidth = 330f;
        const float panelHeight = 365f;
        GUI.Box(new Rect(20f, 20f, panelWidth, panelHeight), GUIContent.none);

        GUILayout.BeginArea(new Rect(38f, 34f, panelWidth - 36f, panelHeight - 24f));
        GUILayout.Label("VIRTUAL GO-KART BOX", titleStyle);
        GUILayout.Label("FIXED-STEP CONTROL DEMO", labelStyle);
        GUILayout.Space(14f);

        GUILayout.BeginHorizontal();
        GUILayout.Label("PHYSICS LOOP", labelStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label("50 Hz  |  0.02 s", valueStyle);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("FixedUpdate ticks", labelStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label(fixedTickCount.ToString("N0"), valueStyle);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Lap", labelStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label(lapCount.ToString("00"), valueStyle);
        GUILayout.EndHorizontal();
        GUILayout.Space(12f);

        DrawCommandBar("STEERING", steeringCommand, "L", "R");
        DrawCommandBar("THROTTLE", throttleCommand, "REV", "FWD");
        GUILayout.Space(8f);
        GUILayout.BeginHorizontal();
        GUILayout.Label("SPEED", labelStyle);
        GUILayout.FlexibleSpace();
        GUILayout.Label($"{kartBody.linearVelocity.magnitude:0.0} m/s", valueStyle);
        GUILayout.EndHorizontal();

        GUILayout.Space(16f);
        GUILayout.Label("W / S or UP / DOWN   throttle / reverse", labelStyle);
        GUILayout.Label("A / D or LEFT / RIGHT   steer", labelStyle);
        GUILayout.Label("R   reset kart", labelStyle);
        GUILayout.Space(8f);
        GUILayout.Label("LOCAL SIMULATION ONLY - no GPIO/network output", labelStyle);
        GUILayout.EndArea();
    }

    private void BuildCircuit()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            mainCamera.orthographic = true;
            mainCamera.orthographicSize = 5.6f;
            mainCamera.backgroundColor = new Color(0.035f, 0.12f, 0.09f);
            mainCamera.transform.position = new Vector3(0f, 0f, -10f);
        }

        CreateSpriteObject("Grass", CreateSolidSprite(new Color(0.08f, 0.27f, 0.16f)), 30f, 20f, 3f);

        GameObject track = new GameObject("Oval Circuit");
        track.transform.position = new Vector3(0f, 0f, 2f);
        track.transform.localScale = new Vector3(TrackScaleX * 2f, TrackScaleY * 2f, 1f);
        SpriteRenderer trackRenderer = track.AddComponent<SpriteRenderer>();
        trackRenderer.sprite = CreateTrackSprite();

        CreateTrackBoundary("Outer Track Barrier", OuterTrackRadius);
        CreateTrackBoundary("Inner Track Barrier", InnerTrackRadius);
    }

    private void BuildKart()
    {
        transform.position = new Vector3(0f, -TrackScaleY * 0.78f, 0f);
        transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        transform.localScale = Vector3.one;
        gameObject.name = "Virtual Go-Kart";

        SpriteRenderer renderer = gameObject.AddComponent<SpriteRenderer>();
        renderer.sprite = CreateKartSprite();
        renderer.sortingOrder = 2;

        kartBody = gameObject.AddComponent<Rigidbody2D>();
        kartBody.gravityScale = 0f;
        kartBody.linearDamping = 0.7f;
        kartBody.angularDamping = 0f;
        kartBody.interpolation = RigidbodyInterpolation2D.Interpolate;
        kartBody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D collider = gameObject.AddComponent<CircleCollider2D>();
        collider.radius = 0.31f;
        collider.sharedMaterial = new PhysicsMaterial2D("Kart Grip")
        {
            friction = 0f,
            bounciness = 0.12f
        };
    }

    private void BuildStartLine()
    {
        GameObject finish = new GameObject("Lap Start Line");
        finish.tag = "Finish";
        finish.transform.position = new Vector3(0f, -TrackScaleY * 0.78f, 0f);
        BoxCollider2D trigger = finish.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(0.2f, 1f);

        Sprite white = CreateSolidSprite(new Color(0.92f, 0.95f, 0.88f));
        Sprite yellow = CreateSolidSprite(new Color(1f, 0.68f, 0.16f));
        for (int i = 0; i < 8; i++)
        {
            float x = (i - 3.5f) * 0.17f;
            CreateSpriteObject("Start Stripe " + (i + 1), i % 2 == 0 ? white : yellow,
                0.16f, 0.72f, -0.1f, new Vector2(x, -TrackScaleY * 0.78f));
        }
    }

    private void CreateTrackBoundary(string objectName, float radius)
    {
        GameObject barrier = new GameObject(objectName);
        barrier.transform.localScale = new Vector3(TrackScaleX, TrackScaleY, 1f);
        EdgeCollider2D edge = barrier.AddComponent<EdgeCollider2D>();
        Vector2[] points = new Vector2[97];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = i * Mathf.PI * 2f / (points.Length - 1);
            points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        edge.points = points;
    }

    private GameObject CreateSpriteObject(string objectName, Sprite sprite, float width, float height,
        float z, Vector2? position = null)
    {
        GameObject spriteObject = new GameObject(objectName);
        Vector2 objectPosition = position ?? Vector2.zero;
        spriteObject.transform.position = new Vector3(objectPosition.x, objectPosition.y, z);
        spriteObject.transform.localScale = new Vector3(width, height, 1f);
        SpriteRenderer renderer = spriteObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        return spriteObject;
    }

    private static Sprite CreateSolidSprite(Color color)
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
    }

    private static Sprite CreateTrackSprite()
    {
        const int size = 512;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        Color grass = new Color(0.09f, 0.30f, 0.18f);
        Color asphalt = new Color(0.20f, 0.22f, 0.23f);
        Color border = new Color(0.82f, 0.84f, 0.78f);
        Color centerLine = new Color(0.95f, 0.72f, 0.26f);

        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) / size * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float radius = Mathf.Sqrt(nx * nx + ny * ny);
                Color pixel = grass;

                if (radius >= InnerTrackRadius && radius <= OuterTrackRadius)
                {
                    pixel = asphalt;
                    if (Mathf.Abs(radius - OuterTrackRadius) < 0.018f
                        || Mathf.Abs(radius - InnerTrackRadius) < 0.018f)
                    {
                        pixel = border;
                    }
                    else if (Mathf.Abs(radius - 0.79f) < 0.006f
                        && Mathf.Sin(Mathf.Atan2(ny, nx) * 18f) > 0.2f)
                    {
                        pixel = centerLine;
                    }
                }

                texture.SetPixel(x, y, pixel);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateKartSprite()
    {
        const int width = 64;
        const int height = 96;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color blue = new Color(0.06f, 0.72f, 0.96f);
        Color dark = new Color(0.035f, 0.06f, 0.08f);
        Color glass = new Color(0.70f, 0.91f, 0.96f);
        Color orange = new Color(1f, 0.42f, 0.12f);

        for (int y = 0; y < height; y++)
        {
            float normalizedY = (y - height * 0.5f) / (height * 0.5f);
            int bodyHalfWidth = Mathf.RoundToInt(Mathf.Lerp(14f, 24f,
                Mathf.Clamp01((normalizedY + 1f) * 0.5f)));
            for (int x = 0; x < width; x++)
            {
                int centeredX = x - width / 2;
                Color pixel = clear;

                if (Mathf.Abs(centeredX) >= 20 && Mathf.Abs(centeredX) <= 27
                    && (y < 25 || y > 67))
                {
                    pixel = dark;
                }
                else if (Mathf.Abs(centeredX) <= bodyHalfWidth && y >= 7 && y <= 88)
                {
                    pixel = blue;
                    if (y >= 53 && y <= 72 && Mathf.Abs(centeredX) <= 10)
                    {
                        pixel = glass;
                    }
                    if (y >= 79 && y <= 84 && Mathf.Abs(centeredX) <= 13)
                    {
                        pixel = orange;
                    }
                }

                texture.SetPixel(x, y, pixel);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, width, height),
            new Vector2(0.5f, 0.5f), 100f);
    }

    private static float ReadAxis(KeyControl negativeA, KeyControl positiveA, KeyControl negativeB, KeyControl positiveB)
    {
        float value = 0f;
        if (negativeA.isPressed || negativeB.isPressed)
        {
            value -= 1f;
        }
        if (positiveA.isPressed || positiveB.isPressed)
        {
            value += 1f;
        }
        return Mathf.Clamp(value, -1f, 1f);
    }

    private void ResetKart()
    {
        kartBody.linearVelocity = Vector2.zero;
        kartBody.angularVelocity = 0f;
        transform.position = new Vector3(0f, -TrackScaleY * 0.78f, 0f);
        transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        steeringCommand = 0f;
        throttleCommand = 0f;
        lapCount = 0;
        hasCrossedStartLine = false;
    }

    private void DrawCommandBar(string label, float value, string negativeLabel, string positiveLabel)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, labelStyle, GUILayout.Width(90f));
        GUILayout.Label(negativeLabel, labelStyle, GUILayout.Width(34f));
        Rect bar = GUILayoutUtility.GetRect(120f, 18f, GUILayout.ExpandWidth(true));
        DrawBar(bar, value);
        GUILayout.Label(positiveLabel, labelStyle, GUILayout.Width(34f));
        GUILayout.EndHorizontal();
        GUILayout.Label(value.ToString("+0.00;-0.00;0.00"), valueStyle);
    }

    private void DrawBar(Rect rect, float value)
    {
        GUI.DrawTexture(rect, guiPixel);
        float center = rect.x + rect.width * 0.5f;
        GUI.DrawTexture(new Rect(center - 1f, rect.y, 2f, rect.height),
            Texture2D.whiteTexture);

        float magnitude = Mathf.Abs(value) * rect.width * 0.5f;
        if (magnitude > 0f)
        {
            Color previousColor = GUI.color;
            GUI.color = value < 0f ? new Color(1f, 0.59f, 0.24f) : new Color(0.12f, 0.78f, 0.87f);
            GUI.DrawTexture(new Rect(value < 0f ? center - magnitude : center, rect.y + 3f,
                magnitude, rect.height - 6f), Texture2D.whiteTexture);
            GUI.color = previousColor;
        }
    }

    private void EnsureGuiStyles()
    {
        if (titleStyle != null)
        {
            return;
        }

        guiPixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        guiPixel.SetPixel(0, 0, new Color(0.12f, 0.16f, 0.17f, 1f));
        guiPixel.Apply();

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.35f, 0.88f, 0.94f) }
        };
        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            normal = { textColor = new Color(0.75f, 0.82f, 0.82f) }
        };
        valueStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = Color.white }
        };
    }
}
