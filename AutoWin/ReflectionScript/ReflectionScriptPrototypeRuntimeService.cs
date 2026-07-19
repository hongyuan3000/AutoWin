using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptPrototypeRuntimeLoadOptions
{
    public bool OnlyPromotable { get; set; } = true;

    public ReflectionScriptPrototypeRuntimePromotionPolicy Policy { get; set; }
}

public sealed class ReflectionScriptPrototypeRuntimePromotionPolicy
{
    public string[] AllowedPrototypeHashes { get; set; } = [];

    public string[] AllowedPrototypeRecSites { get; set; } = [];

    public string[] AllowedGeneratedTypeNames { get; set; } = [];

    public bool RequireNoRuntimeFallback { get; set; }

    public DateTime? MinimumCompiledAtUtc { get; set; }

    public ReflectionScriptPrototypeRuntimeCandidateOrder Order { get; set; } = ReflectionScriptPrototypeRuntimeCandidateOrder.NewestFirst;
}

public enum ReflectionScriptPrototypeRuntimeCandidateOrder
{
    NewestFirst,
    OldestFirst,
    PrototypeHashAscending,
    PrototypeHashDescending
}

public sealed class ReflectionScriptPrototypeRuntimeLoadResult
{
    public bool Success => this.Issues.All(issue => issue.Severity != "Error");

    public ReflectionScriptPrototypeRuntimeLoadedCandidate[] LoadedCandidates { get; init; } = [];

    public ReflectionScriptPrototypeRuntimeIssue[] Issues { get; init; } = [];
}

public sealed class ReflectionScriptPrototypeRuntimeLoadedCandidate
{
    public ReflectionScriptPrototypeCandidate Candidate { get; init; }

    public Type GeneratedType { get; init; }

    public RuntimeAssemblyLoadResult AssemblyLoadResult { get; init; }
}

public sealed class ReflectionScriptPrototypeRuntimePromoteResult
{
    public bool Success => this.HotSwapResult?.Success == true;

    public ReflectionScriptPrototypeRuntimeLoadedCandidate Candidate { get; init; }

    public ReflectionScriptPrototypeHotSwapResult HotSwapResult { get; init; }

    public ReflectionScriptPrototypePromotionReconcileResult ReconcileResult { get; init; }

    public ReflectionScriptPrototypePromotionReport PromotionReport { get; init; }

    public ReflectionScriptPrototypeRuntimeIssue[] Issues { get; init; } = [];
}

public sealed class ReflectionScriptPrototypeRuntimeIssue
{
    public string Severity { get; init; } = "";

    public string Code { get; init; } = "";

    public string Message { get; init; } = "";

    public string PackageDirectory { get; init; } = "";
}

public sealed class ReflectionScriptPrototypeRuntimeService
{
    public ReflectionScriptPrototypeRuntimeLoadResult LoadCompiledCandidates(
        string packageRoot,
        DynHost host = null,
        ReflectionScriptPrototypeRuntimeLoadOptions options = null)
    {
        options ??= new ReflectionScriptPrototypeRuntimeLoadOptions();
        ReflectionScriptPrototypeCandidateRegistry registry = new();
        List<ReflectionScriptPrototypeRuntimeLoadedCandidate> loaded = [];
        List<ReflectionScriptPrototypeRuntimeIssue> issues = [];
        foreach (ReflectionScriptPrototypeCandidate candidate in registry.ListCandidatesForHost(host, packageRoot))
        {
            if (options.OnlyPromotable && !candidate.CanPromote)
            {
                continue;
            }

            if (!MatchesPolicy(candidate, options.Policy))
            {
                continue;
            }

            ReflectionScriptPrototypeCandidateLoadResult load = registry.LoadGeneratedType(candidate);
            if (!load.Success)
            {
                issues.Add(new ReflectionScriptPrototypeRuntimeIssue
                {
                    Severity = "Error",
                    Code = "RSPR_CANDIDATE_LOAD_FAILED",
                    Message = load.ErrorMessage,
                    PackageDirectory = candidate.PackageDirectory
                });
                continue;
            }

            loaded.Add(new ReflectionScriptPrototypeRuntimeLoadedCandidate
            {
                Candidate = candidate,
                GeneratedType = load.GeneratedType,
                AssemblyLoadResult = load.AssemblyLoadResult
            });
        }

        return new ReflectionScriptPrototypeRuntimeLoadResult
        {
            LoadedCandidates = loaded.ToArray(),
            Issues = issues.ToArray()
        };
    }

    public ReflectionScriptPrototypeRuntimePromoteResult PromoteLatestCandidate(
        DynHost host,
        string packageRoot,
        ReflectionScriptPrototypeHotSwapOptions hotSwapOptions = null)
    {
        return PromoteCandidate(host, packageRoot, null, hotSwapOptions);
    }

    public ReflectionScriptPrototypeRuntimePromoteResult PromoteCandidate(
        DynHost host,
        string packageRoot,
        ReflectionScriptPrototypeRuntimePromotionPolicy policy = null,
        ReflectionScriptPrototypeHotSwapOptions hotSwapOptions = null)
    {
        if (host is null)
        {
            return Failure("RSPR_HOST_REQUIRED", "A host is required.", "");
        }

        ReflectionScriptPrototypeRuntimeLoadResult load = LoadCompiledCandidates(
            packageRoot,
            host,
            new ReflectionScriptPrototypeRuntimeLoadOptions
            {
                OnlyPromotable = true,
                Policy = policy
            });
        ReflectionScriptPrototypeRuntimeLoadedCandidate candidate = OrderCandidates(load.LoadedCandidates, policy).FirstOrDefault();
        if (candidate is null)
        {
            return new ReflectionScriptPrototypeRuntimePromoteResult
            {
                Issues = load.Issues.Length > 0
                    ? load.Issues
                    :
                    [
                        new ReflectionScriptPrototypeRuntimeIssue
                        {
                            Severity = "Error",
                            Code = "RSPR_NO_PROMOTABLE_CANDIDATE",
                            Message = "No promotable compiled prototype candidates were found.",
                            PackageDirectory = packageRoot ?? ""
                        }
                    ]
            };
        }

        ReflectionScriptPrototypeHotSwapResult hotSwap =
            new ReflectionScriptPrototypeHotSwapService().HotSwap(host, candidate.GeneratedType, hotSwapOptions);
        ReflectionScriptPrototypePromotionReconcileResult reconcile = hotSwap.Success
            ? new ReflectionScriptPrototypePromotionReconciler().Reconcile(host, candidate.GeneratedType, candidate.Candidate?.PackageDirectory)
            : null;
        ReflectionScriptPrototypePromotionReport report = hotSwap.Success
            ? new ReflectionScriptPrototypePromotionLifecycleService().SavePromotionReport(
                host,
                candidate.Candidate?.PackageDirectory,
                candidate.GeneratedType,
                hotSwap,
                reconcile,
                candidate.Candidate)
            : null;
        return new ReflectionScriptPrototypeRuntimePromoteResult
        {
            Candidate = candidate,
            HotSwapResult = hotSwap,
            ReconcileResult = reconcile,
            PromotionReport = report,
            Issues = hotSwap.Success
                ? load.Issues
                :
                [
                    .. load.Issues,
                    new ReflectionScriptPrototypeRuntimeIssue
                    {
                        Severity = "Error",
                        Code = hotSwap.Status,
                        Message = hotSwap.Message,
                        PackageDirectory = candidate.Candidate?.PackageDirectory ?? ""
                    }
                ]
        };
    }

    private static bool MatchesPolicy(
        ReflectionScriptPrototypeCandidate candidate,
        ReflectionScriptPrototypeRuntimePromotionPolicy policy)
    {
        if (candidate is null)
        {
            return false;
        }

        if (policy is null)
        {
            return true;
        }

        if (policy.RequireNoRuntimeFallback && candidate.RuntimeFallbackCount > 0)
        {
            return false;
        }

        if (policy.MinimumCompiledAtUtc is DateTime minimum
            && candidate.CompiledAtUtc < minimum.ToUniversalTime())
        {
            return false;
        }

        if ((policy.AllowedPrototypeHashes ?? []).Length > 0
            && !(policy.AllowedPrototypeHashes ?? []).Any(hash =>
                string.Equals(hash, candidate.PrototypeHash, StringComparison.OrdinalIgnoreCase)
                || string.Equals(hash, candidate.PrototypeHashShort, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if ((policy.AllowedPrototypeRecSites ?? []).Length > 0
            && !(policy.AllowedPrototypeRecSites ?? []).Any(recSite =>
                string.Equals(recSite, candidate.PrototypeRecSite, StringComparison.OrdinalIgnoreCase)
                || string.Equals(recSite, candidate.PrototypeRecSiteShort, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if ((policy.AllowedGeneratedTypeNames ?? []).Length > 0
            && !(policy.AllowedGeneratedTypeNames ?? []).Any(typeName =>
                string.Equals(typeName, candidate.GeneratedTypeFullName, StringComparison.Ordinal)
                || string.Equals(typeName, candidate.PackageName, StringComparison.Ordinal)))
        {
            return false;
        }

        return true;
    }

    private static IEnumerable<ReflectionScriptPrototypeRuntimeLoadedCandidate> OrderCandidates(
        IEnumerable<ReflectionScriptPrototypeRuntimeLoadedCandidate> candidates,
        ReflectionScriptPrototypeRuntimePromotionPolicy policy)
    {
        ReflectionScriptPrototypeRuntimeCandidateOrder order =
            policy?.Order ?? ReflectionScriptPrototypeRuntimeCandidateOrder.NewestFirst;
        return order switch
        {
            ReflectionScriptPrototypeRuntimeCandidateOrder.OldestFirst => candidates
                .OrderBy(item => item.Candidate?.CompiledAtUtc ?? DateTime.MinValue)
                .ThenBy(item => item.Candidate?.PrototypeHash ?? "", StringComparer.OrdinalIgnoreCase),
            ReflectionScriptPrototypeRuntimeCandidateOrder.PrototypeHashAscending => candidates
                .OrderBy(item => item.Candidate?.PrototypeHash ?? "", StringComparer.OrdinalIgnoreCase),
            ReflectionScriptPrototypeRuntimeCandidateOrder.PrototypeHashDescending => candidates
                .OrderByDescending(item => item.Candidate?.PrototypeHash ?? "", StringComparer.OrdinalIgnoreCase),
            _ => candidates
                .OrderByDescending(item => item.Candidate?.CompiledAtUtc ?? DateTime.MinValue)
                .ThenByDescending(item => item.Candidate?.PrototypeHash ?? "", StringComparer.OrdinalIgnoreCase)
        };
    }

    private static ReflectionScriptPrototypeRuntimePromoteResult Failure(string code, string message, string packageDirectory)
    {
        return new ReflectionScriptPrototypeRuntimePromoteResult
        {
            Issues =
            [
                new ReflectionScriptPrototypeRuntimeIssue
                {
                    Severity = "Error",
                    Code = code ?? "",
                    Message = message ?? "",
                    PackageDirectory = packageDirectory ?? ""
                }
            ]
        };
    }
}
