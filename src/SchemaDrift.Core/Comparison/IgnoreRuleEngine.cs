using System.Text.RegularExpressions;
using SchemaDrift.Core.Configuration;

namespace SchemaDrift.Core.Comparison;

public class IgnoreRuleEngine
{
    private readonly List<IgnoreRule> _rules;

    public IgnoreRuleEngine(IEnumerable<IgnoreRule> rules)
    {
        _rules = rules.ToList();
    }

    public IgnoreRuleEngine(SchemaDriftConfig config)
    {
        _rules = config.Ignore?.Rules ?? new List<IgnoreRule>();
    }

    public bool ShouldIgnore(SchemaChange change)
    {
        foreach (var rule in _rules)
        {
            if (MatchesRule(change, rule))
                return true;
        }
        return false;
    }

    private bool MatchesRule(SchemaChange change, IgnoreRule rule)
    {
        // If the rule specifies an object type, it must match
        if (!string.IsNullOrEmpty(rule.Type))
        {
            if (!string.Equals(rule.Type, change.ObjectType.ToString(), StringComparison.OrdinalIgnoreCase))
                return false;
        }

        // Pattern matching against object name
        if (!string.IsNullOrEmpty(rule.Pattern))
        {
            var objectName = change.ObjectName;
            if (!MatchesPattern(objectName, rule.Pattern))
                return false;
        }

        // Schema filter
        if (!string.IsNullOrEmpty(rule.Schema))
        {
            var parts = change.ObjectName.Split('.', 2);
            if (parts.Length >= 2 && !string.Equals(parts[0], rule.Schema, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    public static bool MatchesPattern(string input, string pattern)
    {
        // Convert glob pattern to regex
        // * = any characters, ? = single character
        var regexPattern = "^" + Regex.Escape(pattern)
            .Replace("\\*", ".*")
            .Replace("\\?", ".") + "$";

        return Regex.IsMatch(input, regexPattern, RegexOptions.IgnoreCase);
    }
}
