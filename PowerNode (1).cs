using System.Collections.Generic;
using UnityEngine;

public enum NodeType { Generator, Substation, Consumer }

public class PowerNode : MonoBehaviour
{
    [Header("Node Settings")]
    public string nodeId;
    public NodeType type;

    [Tooltip("Hard cap on how much power this node can hold/draw at once. Enforced during simulation.")]
    public float maxCapacity = 100f;

    [Header("Live Metrics")]
    [Tooltip("Positive for supply, negative for demand/deficit. For Consumers, this resets to -baseDemand each tick.")]
    public float currentPower;

    [Header("Consumer Settings")]
    [Tooltip("Only used when type == Consumer. How much power this node demands every tick, before any is delivered.")]
    public float baseDemand = 10f;

    // Keeps track of physical connections to other nodes
    [HideInInspector]
    public List<PowerLine> connections = new List<PowerLine>();

    private void Start()
    {
        if (string.IsNullOrEmpty(nodeId))
        {
            nodeId = gameObject.name;
        }

        // Auto-register with any manager already in the scene so nodes
        // spawned after PowerGridManager.Start() still get simulated.
        PowerGridManager manager = PowerGridManager.Instance;
        if (manager != null)
        {
            manager.RegisterNode(this);
        }

        // Consumers start the game already demanding power.
        if (type == NodeType.Consumer)
        {
            currentPower = -baseDemand;
        }
    }

    private void OnDestroy()
    {
        PowerGridManager manager = PowerGridManager.Instance;
        if (manager != null)
        {
            manager.UnregisterNode(this);
        }
    }

    /// <summary>
    /// Called by PowerGridManager at the start of every simulation tick.
    /// Resets consumer demand so it doesn't just stay "satisfied" forever
    /// after being filled once. Generators and Substations are left alone
    /// here -- their currentPower is driven externally (e.g. a solar
    /// generator script) or by the flow they receive during the tick.
    /// </summary>
    public void ResetForTick()
    {
        if (type == NodeType.Consumer)
        {
            currentPower = -baseDemand;
        }
    }

    /// <summary>
    /// Attempts to add power to this node, respecting maxCapacity.
    /// Returns the amount actually accepted (may be less than requested).
    /// </summary>
    public float ReceivePower(float amount)
    {
        if (amount <= 0f) return 0f;

        float headroom = maxCapacity - currentPower;
        if (headroom <= 0f) return 0f;

        float accepted = Mathf.Min(amount, headroom);
        currentPower += accepted;
        return accepted;
    }

    // Visual aid in the Unity Editor to see node status
    private void OnDrawGizmos()
    {
        switch (type)
        {
            case NodeType.Generator: Gizmos.color = Color.green; break;
            case NodeType.Substation: Gizmos.color = Color.yellow; break;
            case NodeType.Consumer: Gizmos.color = Color.red; break;
        }
        Gizmos.DrawWireSphere(transform.position, 1f);
    }
}
