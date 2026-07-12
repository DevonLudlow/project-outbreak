using System;
using System.Collections.Generic;
using UnityEngine;

public class PowerGridManager : MonoBehaviour
{
    [Header("Simulation Settings")]
    [Tooltip("How often the grid updates in seconds.")]
    public float tickRate = 1.0f;

    [Tooltip("Safety cap on propagation passes per tick, in case of a pathological/cyclic graph. " +
             "Normally the sim settles in far fewer passes than this.")]
    public int maxPassesPerTick = 32;

    // Simple singleton so PowerNode/PowerLine can register themselves
    // without needing a manual reference wired up in the Inspector.
    public static PowerGridManager Instance { get; private set; }

    private List<PowerNode> allNodes = new List<PowerNode>();
    private List<PowerLine> allLines = new List<PowerLine>();
    private float timer;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"Multiple PowerGridManager instances detected. Destroying duplicate on {gameObject.name}.");
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        // Find all nodes and lines existing in the scene at startup.
        // Anything spawned later calls RegisterNode/RegisterLine itself.
        PowerNode[] existingNodes = FindObjectsByType<PowerNode>(FindObjectsSortMode.None);
        PowerLine[] existingLines = FindObjectsByType<PowerLine>(FindObjectsSortMode.None);

        foreach (var node in existingNodes) RegisterNode(node);
        foreach (var line in existingLines) RegisterLine(line);
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer >= tickRate)
        {
            SimulateGridTick();
            timer = 0f;
        }
    }

    /// <summary>
    /// Registers a node with the grid if it isn't already tracked.
    /// Safe to call multiple times, and safe to call before Start()
    /// has run (e.g. from a node's own Start(), since node/manager
    /// script execution order isn't guaranteed).
    /// </summary>
    public void RegisterNode(PowerNode node)
    {
        if (node == null || allNodes.Contains(node)) return;
        allNodes.Add(node);
    }

    public void UnregisterNode(PowerNode node)
    {
        if (node == null) return;
        allNodes.Remove(node);
        // Also drop any lines that reference this node so the sim doesn't
        // null-ref against a destroyed node next tick.
        allLines.RemoveAll(l => l == null || l.sourceNode == node || l.destinationNode == node);
    }

    /// <summary>
    /// Registers a line with the grid and links it to its source/destination
    /// nodes' connection lists. Safe to call multiple times.
    /// </summary>
    public void RegisterLine(PowerLine line)
    {
        if (line == null || allLines.Contains(line)) return;
        allLines.Add(line);

        if (line.sourceNode != null && !line.sourceNode.connections.Contains(line))
        {
            line.sourceNode.connections.Add(line);
        }
        if (line.destinationNode != null && !line.destinationNode.connections.Contains(line))
        {
            line.destinationNode.connections.Add(line);
        }
    }

    public void UnregisterLine(PowerLine line)
    {
        if (line == null) return;
        allLines.Remove(line);
        line.sourceNode?.connections.Remove(line);
        line.destinationNode?.connections.Remove(line);
    }

    private void SimulateGridTick()
    {
        // 1. Reset all line flows for this tick.
        foreach (var line in allLines)
        {
            if (line == null) continue; // defensive: object destroyed but not yet unregistered
            line.currentFlow = 0f;
        }

        // 2. Reset consumer demand back to baseDemand, and leave
        //    generators/substations as-is (generators are expected to have
        //    currentPower driven externally, e.g. by a solar output script).
        foreach (var node in allNodes)
        {
            if (node == null) continue;
            node.ResetForTick();
        }

        // 3. Repeated-pass greedy propagation. A single pass only pushes
        //    power one hop, which stalls out at intermediate Substation
        //    nodes. Running passes until nothing moves lets power flow
        //    through multi-hop chains (Generator -> Substation -> Consumer)
        //    and through grids where a node has multiple upstream sources.
        //    This is not a true max-flow solver, but it correctly settles
        //    any acyclic grid, and the pass cap below keeps a cyclic or
        //    pathological graph from hanging.
        int passes = 0;
        bool anyTransferThisPass;

        do
        {
            anyTransferThisPass = false;
            passes++;

            foreach (var node in allNodes)
            {
                if (node == null) continue;
                // Only nodes currently holding a surplus (>0) can push power
                // out along their connections. A Generator starts with
                // surplus = currentPower; a Substation only has surplus
                // once an earlier pass has fed it more than local demand.
                if (node.currentPower <= 0f) continue;

                foreach (var line in node.connections)
                {
                    if (line == null || !line.isOperational) continue;
                    if (line.sourceNode != node) continue; // only push in the line's defined direction

                    PowerNode target = line.destinationNode;
                    if (target == null) continue;

                    // Room left on this line this tick.
                    float lineHeadroom = line.lineCapacity - line.currentFlow;
                    if (lineHeadroom <= 0f) continue;

                    // How much the target still wants this tick.
                    // Consumers only want power up to their current deficit
                    // (currentPower < 0). Substations have no deficit concept --
                    // they're pass-through/storage nodes, so they'll accept
                    // power any time they have headroom under maxCapacity,
                    // and a later pass in this same loop will push that
                    // power onward to whatever they're connected to.
                    float targetDemand;
                    if (target.type == NodeType.Consumer)
                    {
                        targetDemand = target.currentPower < 0f ? -target.currentPower : 0f;
                    }
                    else
                    {
                        targetDemand = Mathf.Max(0f, target.maxCapacity - target.currentPower);
                    }
                    if (targetDemand <= 0f) continue;

                    float transferAmount = Mathf.Min(Mathf.Min(node.currentPower, lineHeadroom), targetDemand);
                    if (transferAmount <= 0f) continue;

                    float accepted = target.ReceivePower(transferAmount);
                    if (accepted <= 0f) continue;

                    node.currentPower -= accepted;
                    line.currentFlow += accepted;
                    anyTransferThisPass = true;
                }
            }
        }
        while (anyTransferThisPass && passes < maxPassesPerTick);

        if (passes >= maxPassesPerTick && anyTransferThisPass)
        {
            Debug.LogWarning($"PowerGridManager: hit maxPassesPerTick ({maxPassesPerTick}) without settling. " +
                              "Check for a cycle in the grid, or raise maxPassesPerTick.");
        }
    }
}
