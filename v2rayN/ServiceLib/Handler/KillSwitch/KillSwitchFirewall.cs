namespace ServiceLib.Handler.KillSwitch;

/// <param name="Program">Full path</param>
/// <param name="LocalAddresses">The own addresses that are blocked, as they were given</param>
public sealed record KillSwitchRule(string Program, string LocalAddresses);

public interface IKillSwitchFirewall
{
    /// <summary>
    /// Whether the firewall works for the networks in use. Rules do nothing while it is off.
    /// </summary>
    bool IsOn();

    List<KillSwitchRule> GetRules();

    /// <summary>Needs administrator rights</summary>
    void Add(IEnumerable<string> programs, string localAddresses);

    /// <summary>Needs administrator rights</summary>
    void Clear();
}

/// <summary>
/// The rules live in Windows Firewall. They stay when UtCY or a core crashes, and can be seen and removed there.
/// </summary>
[SupportedOSPlatform("windows")]
public class KillSwitchFirewall : IKillSwitchFirewall
{
    private const int DirectionOut = 2;
    private const int ActionBlock = 0;
    private const int AllProfiles = int.MaxValue;
    private static readonly int[] _profiles = [1, 2, 4];

    private static dynamic Create(string progId)
    {
        return Activator.CreateInstance(Type.GetTypeFromProgID(progId, true)!)!;
    }

    private static dynamic GetPolicy() => Create("HNetCfg.FwPolicy2");

    public bool IsOn()
    {
        var policy = GetPolicy();
        int inUse = policy.CurrentProfileTypes;
        return _profiles.Where(t => (inUse & t) != 0).All(t => (bool)policy.FirewallEnabled[t]);
    }

    public List<KillSwitchRule> GetRules()
    {
        var result = new List<KillSwitchRule>();
        var rules = GetPolicy().Rules;
        if (!Exists(rules))
        {
            return result;
        }
        foreach (var rule in rules)
        {
            if ((string)rule.Name == KillSwitchRules.Name && (bool)rule.Enabled)
            {
                result.Add(new((string?)rule.ApplicationName ?? "", (string?)rule.Description ?? ""));
            }
        }
        return result;
    }

    private static bool Exists(dynamic rules)
    {
        try
        {
            return rules.Item(KillSwitchRules.Name) != null;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }

    public void Add(IEnumerable<string> programs, string localAddresses)
    {
        var rules = GetPolicy().Rules;
        foreach (var program in programs)
        {
            try
            {
                rules.Add(CreateRule(program, localAddresses));
            }
            catch (Exception ex)
            {
                // The others are still protected, the missing one is noticed when the rules are read
                Logging.SaveLog(nameof(KillSwitchFirewall), ex);
            }
        }
    }

    /// <summary>
    /// The rule alone, it does nothing until it is added
    /// </summary>
    public static dynamic CreateRule(string program, string localAddresses)
    {
        var rule = Create("HNetCfg.FWRule");
        rule.Name = KillSwitchRules.Name;
        // Windows writes the addresses in its own way, so the text to compare with is kept here
        rule.Description = localAddresses;
        rule.ApplicationName = program;
        rule.Direction = DirectionOut;
        rule.Action = ActionBlock;
        rule.Profiles = AllProfiles;
        rule.LocalAddresses = localAddresses;
        rule.RemoteAddresses = KillSwitchRules.Internet;
        rule.Enabled = true;
        return rule;
    }

    public void Clear()
    {
        var rules = GetPolicy().Rules;
        // By name it removes one rule at a time
        for (var i = 0; i < 10000 && Exists(rules); i++)
        {
            rules.Remove(KillSwitchRules.Name);
        }
    }
}
