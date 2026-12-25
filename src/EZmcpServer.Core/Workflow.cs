namespace EZmcpServer.Core;

/// <summary>What the user asked for when building a deployment. Null fields mean "use the default".</summary>
public record DeployRequest(Exposure Exposure, int? Users = null, int Port = Deploy.DefaultPort, string? PublicUrl = null,
    IReadOnlyList<Agent>? Agents = null, IReadOnlyList<McpServerDef>? Servers = null);

/// <summary>Multi-step actions shared by the GUI, the menu UI and the command line, so they cannot drift apart.</summary>
public static class Workflow
{
    /// <summary>The servers ticked in advance: recommended and verified.</summary>
    public static List<McpServerDef> DefaultServers() => Catalog.All().Where(s => s.Verified && s.Recommended).ToList();

    /// <summary>Fill in options for the number of people (simple mode), then build the bundle.
    /// If the build fails, the options go back to what they were.</summary>
    public static async Task<(DeployResult Result, string? Note)> DeployAsync(DeployRequest r, EnvInfo env)
    {
        var fw = Frameworks.Current;
        var before = Parameters.Load(fw);
        string? note = null;
        if (r.Users is { } users)
        {
            var done = Simple.Apply(fw, users);
            note = done.Count == 0 ? L.T("mode.nouser") : L.T("mode.applied", users, string.Join(", ", done));
        }
        try
        {
            var options = new DeployOptions(r.Exposure, r.Port, r.PublicUrl, EZmcpServer.Core.Agents.DefaultEndpoint(fw, env),
                r.Agents ?? EZmcpServer.Core.Agents.All, r.Servers ?? DefaultServers());
            var result = await Deploy.BuildAsync(options, fw, env);
            if (r.Users is { } saved) { Settings.Users = saved; Settings.Save(); }
            return (result, note);
        }
        catch
        {
            if (r.Users is { } n)
                foreach (var key in Simple.Plan(fw, n).Keys)
                    Parameters.Set(fw, Parameters.For(fw).First(p => p.Key == key), before.GetValueOrDefault(key));
            throw;
        }
    }

    /// <summary>Write the planned agent config and the script that starts server and agent together. Returns what to tell the user.</summary>
    public static string ApplyAgent(AgentPlan plan, EnvInfo? env)
    {
        var backups = EZmcpServer.Core.Agents.Apply(plan);
        var start = EZmcpServer.Core.Agents.WriteStartScript(plan.Agent, Frameworks.Current, env?.Gpu, plan.Endpoint);
        return string.Join("\n", new[]
            {
                L.T("agent.done", string.Join("\n  ", plan.Files.Select(f => f.Path)), start),
                L.T("agent.run", EZmcpServer.Core.Agents.LaunchCommand(plan.Agent, plan.Endpoint.Model)),
            }
            .Concat(backups.Select(b => L.T("agent.backup", b))));
    }

    /// <summary>Plan every tool found on this computer. A tool with room for only one model is left out when the user
    /// already has another one there, unless they ask for it by name or allow replacing. Reason says why a tool was left out.</summary>
    public static List<(Agent Agent, AgentPlan? Plan, string? Reason)> PlanDetected(Endpoint endpoint, IReadOnlyList<McpServerDef> servers, EnvInfo env, bool replace = false) =>
        EZmcpServer.Core.Agents.All.Where(EZmcpServer.Core.Agents.Detected).Select(a =>
        {
            try
            {
                var plan = EZmcpServer.Core.Agents.Plan(a, endpoint, servers, env);
                return plan.Replaces != null && !replace ? (a, null, L.T("agent.keepsmodel", plan.Replaces)) : (a, plan, (string?)null);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException) { return (a, (AgentPlan?)null, ex.Message); }
        }).ToList();
}

/// <summary>Where a missing step is fixed; each UI maps this to its own page or command.</summary>
public enum StepTarget { Install, Models, Hub, Params, Agents }

public record SetupStep(string Title, bool Done, string Hint, StepTarget Target);

/// <summary>The path from a fresh machine to a working setup, checked against what is really there.</summary>
public static class Readiness
{
    public static async Task<List<SetupStep>> CheckAsync(EnvInfo env)
    {
        var fw = Frameworks.Current;
        var item = Installers.Find(fw.Id);
        var installed = item?.Installed ?? false;
        var install = new SetupStep(L.T("step.framework", fw.Name), installed,
            item?.Unsupported == true ? L.T("fw.apple") : L.T("step.framework.hint"), StepTarget.Install);

        var chosen = ModelSettings.Load();
        var ollama = fw.Id == "ollama";
        // ollama must have the weights; the others fetch the chosen model on first start at the latest
        var hasModel = !ollama ? chosen != null
            : chosen != null ? ModelAdvisor.IsInstalled(chosen, env) : env.OllamaModels.Count > 0;
        var model = new SetupStep(L.T("step.model"), hasModel, L.T(ollama ? "step.model.ollama" : "step.model.hint"),
            ollama ? StepTarget.Models : StepTarget.Hub);

        var running = ollama ? env.OllamaRunning : await RespondsAsync(Agents.DefaultEndpoint(fw, env).BaseUrl);
        var server = new SetupStep(L.T("step.server"), running,
            L.T("step.server.hint", ollama ? "ollama serve" : "ezmcp command"), StepTarget.Params);

        // ollama can only list its models while the service is up
        return ollama ? new() { install, server, model } : new() { install, model, server };
    }

    /// <summary>One line saying what to do next.</summary>
    public static string Next(IReadOnlyList<SetupStep> steps) =>
        steps.FirstOrDefault(s => !s.Done) is { } s ? L.T("step.next", s.Title, s.Hint) : L.T("step.done");

    static async Task<bool> RespondsAsync(string baseUrl)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(600) };
            // any answer (even 401) means something is listening
            using var res = await http.GetAsync(baseUrl.TrimEnd('/') + "/models");
            return true;
        }
        catch { return false; }
    }
}
