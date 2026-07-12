using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class PowerLine : MonoBehaviour
{
    [Header("Connected Nodes")]
    public PowerNode sourceNode;
    public PowerNode destinationNode;

    [Header("Line Settings")]
    public float lineCapacity = 50f;
    public bool isOperational = true;

    [Header("Live Metrics")]
    public float currentFlow;

    private LineRenderer lineRenderer;

    // Cached state so Update() only touches the LineRenderer when
    // something has actually changed, instead of every single frame.
    private Vector3 lastSourcePos;
    private Vector3 lastDestPos;
    private float lastLoadPercentage = -1f;
    private bool wasValidLastFrame;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
    }

    private void Start()
    {
        SetupVisualLine();
    }

    private void Update()
    {
        bool isValid = sourceNode != null && destinationNode != null && isOperational;

        if (isValid)
        {
            Vector3 sourcePos = sourceNode.transform.position;
            Vector3 destPos = destinationNode.transform.position;

            // Avoid divide-by-zero if someone sets lineCapacity to 0 in the inspector.
            float loadPercentage = lineCapacity > 0f
                ? Mathf.Clamp01(currentFlow / lineCapacity)
                : 0f;

            bool positionsChanged = !wasValidLastFrame
                || sourcePos != lastSourcePos
                || destPos != lastDestPos;

            bool loadChanged = !Mathf.Approximately(loadPercentage, lastLoadPercentage);

            if (positionsChanged)
            {
                lineRenderer.SetPosition(0, sourcePos);
                lineRenderer.SetPosition(1, destPos);
                lastSourcePos = sourcePos;
                lastDestPos = destPos;
            }

            if (loadChanged)
            {
                Color loadColor = Color.Lerp(Color.blue, Color.red, loadPercentage);
                lineRenderer.startColor = loadColor;
                lineRenderer.endColor = loadColor;
                lastLoadPercentage = loadPercentage;
            }
        }
        else if (wasValidLastFrame || lastLoadPercentage != -2f)
        {
            // Grey out if broken/offline. Only set this once per state change,
            // not every frame, using -2f as a sentinel for "already greyed out".
            lineRenderer.startColor = Color.gray;
            lineRenderer.endColor = Color.gray;
            lastLoadPercentage = -2f;
        }

        wasValidLastFrame = isValid;
    }

    private void SetupVisualLine()
    {
        lineRenderer.positionCount = 2;
        lineRenderer.startWidth = 0.2f;
        lineRenderer.endWidth = 0.2f;
        // Ensure you assign a material to the LineRenderer in the inspector (like Sprites/Default)
    }
}
