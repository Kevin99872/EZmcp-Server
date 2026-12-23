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

    /// <summary>Write the planned agent config and the script that starts server and agent together.</summary>
    public static (string? Backup, string StartScript) ApplyAgent(Agent agent, AgentPlan plan, Endpoint endpoint, EnvInfo? env)
    {
        var backup = EZmcpServer.Core.Agents.Apply(plan);
        return (backup, EZmcpServer.Core.Agents.WriteStartScript(agent, Frameworks.Current, env?.Gpu, endpoint));
    }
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
