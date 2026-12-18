using System.Diagnostics;

namespace OpenHub.Core;

/// <summary>G HUB's agent owns the devices while it runs; OpenHub must not drive them at the same time.</summary>
public sealed class GHubDetector(Func<string, bool> isProcessRunning)
{
    public const string AgentProcess = "lghub_agent";

    public static GHubDetector ForThisMachine() => new(name =>
    {
        var agents = Process.GetProcessesByName(name);
        foreach (var agent in agents) agent.Dispose();
        return agents.Length > 0;
    });

    public bool IsRunning => isProcessRunning(AgentProcess);
}
