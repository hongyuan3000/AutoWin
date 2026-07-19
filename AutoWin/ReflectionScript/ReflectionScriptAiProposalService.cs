using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptAiProposalDocument
{
    public List<ReflectionScriptAiProposalMember> Members { get; set; } = [];
}

public sealed class ReflectionScriptAiProposalMember
{
    public string Name { get; set; } = "";

    public string Kind { get; set; } = "";

    public string ReturnType { get; set; } = "object";

    public List<ReflectionScriptAiProposalParameter> Parameters { get; set; } = [];

    public string Source { get; set; } = "";

    public string Summary { get; set; } = "";

    public string Usage { get; set; } = "";

    public string Notes { get; set; } = "";

    public List<string> Dependencies { get; set; } = [];

    public bool PeerShare { get; set; }
}

public sealed class ReflectionScriptAiProposalParameter
{
    public string Name { get; set; } = "";

    public string Type { get; set; } = "object";
}

public sealed class ReflectionScriptAiProposalPreview
{
    public List<string> Errors { get; } = [];

    public List<ReflectionScriptAiProposalMemberPreview> Members { get; } = [];

    public bool IsValid => this.Errors.Count == 0 && this.Members.All(member => member.IsValid);

    public string ToDisplayText()
    {
        StringBuilder text = new();
        text.AppendLine(this.IsValid ? "Proposal is valid." : "Proposal has errors.");
        if (this.Errors.Count > 0)
        {
            text.AppendLine();
            text.AppendLine("Document errors:");
            foreach (string error in this.Errors)
            {
                text.AppendLine("- " + error);
            }
        }

        foreach (ReflectionScriptAiProposalMemberPreview member in this.Members)
        {
            text.AppendLine();
            text.AppendLine(member.ToDisplayText());
        }

        return text.ToString().TrimEnd();
    }
}

public sealed class ReflectionScriptAiProposalMemberPreview
{
    public ReflectionScriptAiProposalMember Proposal { get; init; }

    public ReflectionScriptEditableMember EditableMember { get; init; }

    public string Action { get; init; } = "Create";

    public string ExtensionMemberKey { get; init; } = "";

    public string IdentityText { get; init; } = "";

    public string IdentityRootName { get; init; } = "";

    public string IdentityForkName { get; init; } = "";

    public bool IdentityIsMainFork { get; init; }

    public bool PeerShare { get; init; }

    public List<string> Errors { get; } = [];

    public bool IsValid => this.Errors.Count == 0 && this.EditableMember is not null;

    public string ToDisplayText()
    {
        StringBuilder text = new();
        text.AppendLine((this.IsValid ? "[valid] " : "[invalid] ") + this.Action + " " + (this.ExtensionMemberKey ?? this.Proposal?.Name));
        if (this.Proposal is not null)
        {
            if (!string.IsNullOrWhiteSpace(this.IdentityText))
            {
                text.AppendLine("  identity: " + this.IdentityText);
            }

            text.AppendLine("  kind: " + this.Proposal.Kind);
            text.AppendLine("  return type: " + this.Proposal.ReturnType);
            text.AppendLine("  peer share: " + (this.PeerShare ? "yes" : "no"));
            if (this.Proposal.Dependencies?.Count > 0)
            {
                text.AppendLine("  dependencies: " + string.Join(", ", this.Proposal.Dependencies));
            }

            if (!string.IsNullOrWhiteSpace(this.Proposal.Summary))
            {
                text.AppendLine("  summary: " + this.Proposal.Summary);
            }

            text.AppendLine("  source:");
            text.AppendLine("```text");
            text.AppendLine(this.Proposal.Source ?? "");
            text.AppendLine("```");
        }

        foreach (string error in this.Errors)
        {
            text.AppendLine("  error: " + error);
        }

        return text.ToString().TrimEnd();
    }
}

public sealed class ReflectionScriptAiProposalApplyResult
{
    public int AppliedCount { get; init; }

    public IReadOnlyList<string> AppliedMemberKeys { get; init; } = [];
}

public sealed class ReflectionScriptAiProposalService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ReflectionScriptExtensionMemberEditorService editorService = new();

    public ReflectionScriptAiProposalPreview Preview(DynHost host, ReflectionScriptContext context, string json)
    {
        ArgumentNullException.ThrowIfNull(host);
        context ??= new ReflectionScriptContext(host);
        ReflectionScriptAiProposalPreview preview = new();
        ReflectionScriptAiProposalDocument document = TryParseDocument(json, preview);
        if (document is null)
        {
            return preview;
        }

        NormalizeProposalDependencies(host, document);
        HashSet<string> proposalNames = new(StringComparer.Ordinal);
        HashSet<string> duplicateNames = document.Members
            .Where(member => !string.IsNullOrWhiteSpace(member?.Name))
            .GroupBy(member => member.Name.Trim(), StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);

        foreach (ReflectionScriptAiProposalMember proposalMember in document.Members)
        {
            ReflectionScriptAiProposalMemberPreview memberPreview = PreviewMember(host, proposalMember, duplicateNames, proposalNames);
            preview.Members.Add(memberPreview);
            if (!string.IsNullOrWhiteSpace(proposalMember?.Name))
            {
                proposalNames.Add(proposalMember.Name.Trim());
            }
        }

        ValidateDependencyGraph(host, preview);
        ValidateDependencyCycles(host, preview);
        return preview;
    }

    public ReflectionScriptAiProposalApplyResult Apply(DynHost host, ReflectionScriptContext context, ReflectionScriptAiProposalPreview preview)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(preview);
        context ??= new ReflectionScriptContext(host);
        if (!preview.IsValid)
        {
            throw new InvalidOperationException("Proposal is not valid.");
        }

        List<string> appliedKeys = new();
        foreach (ReflectionScriptAiProposalMemberPreview memberPreview in preview.Members)
        {
            ReflectionScriptEditableMember saved = this.editorService.SaveAs(
                host,
                DynHost.CurrentHostExtensionPath,
                memberPreview.EditableMember);
            appliedKeys.Add(saved.ExtensionMemberKey);
            if (memberPreview.PeerShare)
            {
                context.AccessPolicy.AllowDynExtensionMember(host.DataType, saved.Name, ReflectionScriptAccessCapability.PeerShare);
                ReflectionScriptAccessPolicy.SetHostAccessPolicy(host, context.AccessPolicy);
            }
        }

        return new ReflectionScriptAiProposalApplyResult
        {
            AppliedCount = appliedKeys.Count,
            AppliedMemberKeys = appliedKeys
        };
    }

    private static ReflectionScriptAiProposalDocument TryParseDocument(string json, ReflectionScriptAiProposalPreview preview)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            preview.Errors.Add("Proposal JSON is empty.");
            return null;
        }

        try
        {
            ReflectionScriptAiProposalDocument document = JsonSerializer.Deserialize<ReflectionScriptAiProposalDocument>(json, JsonOptions);
            if (document is null)
            {
                preview.Errors.Add("Proposal JSON did not contain a document.");
                return null;
            }

            document.Members ??= [];
            if (document.Members.Count == 0)
            {
                preview.Errors.Add("Proposal must contain at least one member.");
            }

            return document;
        }
        catch (JsonException ex)
        {
            preview.Errors.Add("Invalid proposal JSON: " + ex.Message);
            return null;
        }
    }

    private ReflectionScriptAiProposalMemberPreview PreviewMember(
        DynHost host,
        ReflectionScriptAiProposalMember proposal,
        HashSet<string> duplicateNames,
        HashSet<string> priorProposalNames)
    {
        ReflectionScriptAiProposalMemberPreview preview = new()
        {
            Proposal = proposal,
            ExtensionMemberKey = proposal?.Name?.Trim() ?? "",
            PeerShare = proposal?.PeerShare == true
        };

        if (proposal is null)
        {
            preview.Errors.Add("Member proposal is null.");
            return preview;
        }

        string name = proposal.Name?.Trim() ?? "";
        preview = CopyWithIdentity(preview, name);
        if (!ReflectionScriptExtensionMemberIdentity.TryValidateMemberName(name, out string nameError))
        {
            preview.Errors.Add("Invalid member identity name: " + nameError);
        }

        if (duplicateNames.Contains(name))
        {
            preview.Errors.Add("Duplicate proposed member name: " + name);
        }

        if (!TryParseKind(proposal.Kind, out ReflectionScriptEditableMemberKind kind))
        {
            preview.Errors.Add("Kind must be Property or Method.");
        }

        if (string.IsNullOrWhiteSpace(proposal.Source))
        {
            preview.Errors.Add("Source is required.");
        }

        if (!ReflectionScriptTypeCatalog.TryResolveTypeName(proposal.ReturnType, out Type returnType))
        {
            preview.Errors.Add("Return type not found: " + proposal.ReturnType);
        }

        List<(string, Type)> parameters = new();
        HashSet<string> parameterNames = new(StringComparer.Ordinal);
        foreach (ReflectionScriptAiProposalParameter parameter in proposal.Parameters ?? [])
        {
            if (parameter is null)
            {
                preview.Errors.Add("Parameter proposal is null.");
                continue;
            }

            string parameterName = parameter?.Name?.Trim() ?? "";
            if (!IsValidParameterName(parameterName))
            {
                preview.Errors.Add("Parameter name must be a simple identifier.");
                continue;
            }

            if (!parameterNames.Add(parameterName))
            {
                preview.Errors.Add("Duplicate parameter name: " + parameterName);
            }

            if (!ReflectionScriptTypeCatalog.TryResolveTypeName(parameter.Type, out Type parameterType))
            {
                preview.Errors.Add("Parameter type not found for " + parameterName + ": " + parameter.Type);
                continue;
            }

            parameters.Add((parameterName, parameterType));
        }

        if (kind == ReflectionScriptEditableMemberKind.Property && parameters.Count > 0)
        {
            preview.Errors.Add("Property proposals cannot have parameters.");
        }

        foreach (string dependency in proposal.Dependencies ?? [])
        {
            if (!ReflectionScriptExtensionMemberIdentity.TryValidateMemberName(dependency?.Trim(), out string dependencyError))
            {
                preview.Errors.Add("Invalid dependency identity name: " + dependency + ". " + dependencyError);
            }
        }

        if (host.ExtensionMembers.TryGetValue(name, out DynMember existingMember))
        {
            preview = CopyWithAction(preview, existingMember is ReflectionScriptDynProperty or ReflectionScriptDynMethod ? "Update" : "Blocked");
            if (existingMember is not ReflectionScriptDynProperty and not ReflectionScriptDynMethod)
            {
                preview.Errors.Add("Existing member is not a ReflectionScript member: " + name);
            }
        }
        else
        {
            preview = CopyWithAction(preview, priorProposalNames.Contains(name) ? "Duplicate" : "Create");
        }

        if (preview.Errors.Count == 0)
        {
            DynAttribute[] attributes = BuildAttributes(proposal);
            preview = CopyWithEditableMember(
                preview,
                kind == ReflectionScriptEditableMemberKind.Method
                    ? this.editorService.CreateMethod(name, host.DataType, returnType, parameters.ToArray(), proposal.Source, attributes)
                    : this.editorService.CreateProperty(name, host.DataType, returnType, proposal.Source, attributes));
        }

        return preview;
    }

    private static void ValidateDependencyGraph(DynHost host, ReflectionScriptAiProposalPreview preview)
    {
        string[] availableNames = host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .Select(item => item.Key)
            .Concat(preview.Members.Where(member => member.EditableMember is not null).Select(member => member.EditableMember.Name))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        foreach (ReflectionScriptAiProposalMemberPreview memberPreview in preview.Members)
        {
            if (memberPreview.Proposal?.Dependencies is null)
            {
                continue;
            }

            foreach (string dependency in memberPreview.Proposal.Dependencies.Select(dependency => dependency?.Trim()).Where(dependency => !string.IsNullOrWhiteSpace(dependency)))
            {
                if (dependency == memberPreview.Proposal.Name?.Trim())
                {
                    memberPreview.Errors.Add("Member depends on itself: " + dependency);
                }
                else if (!TryResolveDependency(availableNames, dependency, out _, out string[] matches))
                {
                    memberPreview.Errors.Add(matches.Length > 1
                        ? "Ambiguous same-host extension member dependency: " + dependency + " matches " + string.Join(", ", matches)
                        : "Missing same-host extension member dependency: " + dependency);
                }
            }
        }
    }

    private static void ValidateDependencyCycles(DynHost host, ReflectionScriptAiProposalPreview preview)
    {
        Dictionary<string, string[]> graph = host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .ToDictionary(
                item => item.Key,
                item => GetDependencyNames(item.Value).ToArray(),
                StringComparer.Ordinal);

        foreach (ReflectionScriptAiProposalMemberPreview memberPreview in preview.Members.Where(member => member.EditableMember is not null))
        {
            graph[memberPreview.EditableMember.Name] = (memberPreview.Proposal.Dependencies ?? [])
                .Select(dependency => dependency?.Trim())
                .Where(dependency => !string.IsNullOrWhiteSpace(dependency))
                .Select(dependency => TryResolveDependency(graph.Keys, dependency, out string resolvedDependency, out _)
                    ? resolvedDependency
                    : dependency)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }

        Dictionary<string, ReflectionScriptAiProposalMemberPreview> proposed = preview.Members
            .Where(member => member.EditableMember is not null)
            .ToDictionary(member => member.EditableMember.Name, StringComparer.Ordinal);
        HashSet<string> visited = new(StringComparer.Ordinal);
        HashSet<string> visiting = new(StringComparer.Ordinal);
        Stack<string> path = new();

        foreach (string root in proposed.Keys)
        {
            Visit(root);
        }

        void Visit(string name)
        {
            if (visited.Contains(name) || !graph.ContainsKey(name))
            {
                return;
            }

            if (visiting.Contains(name))
            {
                string cycle = string.Join(" -> ", path.Reverse().Append(name));
                if (proposed.TryGetValue(name, out ReflectionScriptAiProposalMemberPreview memberPreview))
                {
                    memberPreview.Errors.Add("Dependency cycle: " + cycle);
                }

                return;
            }

            visiting.Add(name);
            path.Push(name);
            foreach (string dependency in graph[name])
            {
                Visit(dependency);
            }

            path.Pop();
            visiting.Remove(name);
            visited.Add(name);
        }
    }

    private static DynAttribute[] BuildAttributes(ReflectionScriptAiProposalMember proposal)
    {
        List<DynAttribute> attributes = new()
        {
            new ReflectionScriptSourceDynAttribute(proposal.Source ?? "")
        };

        if (!string.IsNullOrWhiteSpace(proposal.Summary)
            || !string.IsNullOrWhiteSpace(proposal.Usage)
            || !string.IsNullOrWhiteSpace(proposal.Notes))
        {
            attributes.Add(new ReflectionScriptDocumentationDynAttribute(proposal.Summary, proposal.Usage)
            {
                Notes = proposal.Notes
            });
        }

        foreach (string dependency in (proposal.Dependencies ?? []).Select(dependency => dependency?.Trim()).Where(dependency => !string.IsNullOrWhiteSpace(dependency)).Distinct(StringComparer.Ordinal))
        {
            attributes.Add(new ReflectionScriptDependencyDynAttribute(dependency));
        }

        return attributes.ToArray();
    }

    private static IEnumerable<string> GetDependencyNames(DynMember member)
    {
        return member.Attributes?
            .OfType<ReflectionScriptDependencyDynAttribute>()
            .Select(attribute => attribute.MemberName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            ?? [];
    }

    private static bool TryParseKind(string value, out ReflectionScriptEditableMemberKind kind)
    {
        return Enum.TryParse(value?.Trim(), ignoreCase: true, out kind);
    }

    private static void NormalizeProposalDependencies(DynHost host, ReflectionScriptAiProposalDocument document)
    {
        string[] availableDependencyKeys = host.ExtensionMembers
            .Where(item => DynHost.IsCurrentHostExtensionKey(item.Key))
            .Select(item => item.Key)
            .Concat((document.Members ?? []).Select(member => member?.Name?.Trim()).Where(name => !string.IsNullOrWhiteSpace(name)))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        foreach (ReflectionScriptAiProposalMember member in document.Members ?? [])
        {
            if (member?.Dependencies is null)
            {
                continue;
            }

            member.Dependencies = member.Dependencies
                .Select(dependency => NormalizeProposalDependency(availableDependencyKeys, dependency))
                .Where(dependency => !string.IsNullOrWhiteSpace(dependency))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(dependency => dependency, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    private static string NormalizeProposalDependency(string[] availableDependencyKeys, string dependency)
    {
        string trimmed = dependency?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            return "";
        }

        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(trimmed);
        return identity.HasMinorPart
            ? trimmed
            : ReflectionScriptExtensionMemberEditorService.NormalizeDependencyName(availableDependencyKeys, trimmed);
    }

    private static bool TryResolveDependency(
        IEnumerable<string> availableNames,
        string dependency,
        out string resolvedDependency,
        out string[] matches)
    {
        return ReflectionScriptExtensionMemberIdentity.TryResolveSingle(
            availableNames,
            dependency,
            out resolvedDependency,
            out matches);
    }

    private static bool IsValidParameterName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || !IsIdentifierStart(name[0]))
        {
            return false;
        }

        return name.All(IsIdentifierPart);
    }

    private static bool IsIdentifierStart(char value)
    {
        return char.IsLetter(value) || value == '_';
    }

    private static bool IsIdentifierPart(char value)
    {
        return char.IsLetterOrDigit(value) || value == '_';
    }

    private static ReflectionScriptAiProposalMemberPreview CopyWithAction(ReflectionScriptAiProposalMemberPreview preview, string action)
    {
        ReflectionScriptAiProposalMemberPreview copy = new()
        {
            Proposal = preview.Proposal,
            EditableMember = preview.EditableMember,
            Action = action,
            ExtensionMemberKey = preview.ExtensionMemberKey,
            IdentityText = preview.IdentityText,
            IdentityRootName = preview.IdentityRootName,
            IdentityForkName = preview.IdentityForkName,
            IdentityIsMainFork = preview.IdentityIsMainFork,
            PeerShare = preview.PeerShare
        };
        copy.Errors.AddRange(preview.Errors);
        return copy;
    }

    private static ReflectionScriptAiProposalMemberPreview CopyWithEditableMember(ReflectionScriptAiProposalMemberPreview preview, ReflectionScriptEditableMember member)
    {
        ReflectionScriptAiProposalMemberPreview copy = new()
        {
            Proposal = preview.Proposal,
            EditableMember = member,
            Action = preview.Action,
            ExtensionMemberKey = preview.ExtensionMemberKey,
            IdentityText = preview.IdentityText,
            IdentityRootName = preview.IdentityRootName,
            IdentityForkName = preview.IdentityForkName,
            IdentityIsMainFork = preview.IdentityIsMainFork,
            PeerShare = preview.PeerShare
        };
        copy.Errors.AddRange(preview.Errors);
        return copy;
    }

    private static ReflectionScriptAiProposalMemberPreview CopyWithIdentity(ReflectionScriptAiProposalMemberPreview preview, string name)
    {
        ReflectionScriptExtensionMemberIdentity identity = ReflectionScriptExtensionMemberIdentity.Parse(name ?? "");
        ReflectionScriptAiProposalMemberPreview copy = new()
        {
            Proposal = preview.Proposal,
            EditableMember = preview.EditableMember,
            Action = preview.Action,
            ExtensionMemberKey = preview.ExtensionMemberKey,
            IdentityText = "root=" + identity.RootName
                + ", fork=" + (identity.IsMainFork ? "(main)" : identity.Minor),
            IdentityRootName = identity.RootName,
            IdentityForkName = identity.Minor,
            IdentityIsMainFork = identity.IsMainFork,
            PeerShare = preview.PeerShare
        };
        foreach (string error in preview.Errors)
        {
            copy.Errors.Add(error);
        }

        return copy;
    }
}
