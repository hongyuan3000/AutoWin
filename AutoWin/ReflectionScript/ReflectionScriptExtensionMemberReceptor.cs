using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberReceptor
{
    private const string AttachmentKey = "AutoWin.ReflectionScript.EmReceptor.Offers";
    private const int MaxTrialSummaryTextLength = 500;

    private readonly DynHost host;
    private readonly ReflectionScriptAccessPolicy accessPolicy;
    private readonly ReflectionScriptExtensionMemberPeerShareService peerShareService = new();

    public ReflectionScriptExtensionMemberReceptor(DynHost host, ReflectionScriptAccessPolicy accessPolicy)
    {
        this.host = host ?? new DynHost(new object(), typeof(object));
        this.accessPolicy = accessPolicy ?? new ReflectionScriptAccessPolicy();
    }

    [PeerAccessibleDyn]
    public int Count
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(Count));
            return GetOffers().Count;
        }
    }

    [PeerAccessibleDyn]
    public int PendingCount
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(PendingCount));
            return GetOffers().Count(offer => offer.Status == ReflectionScriptExtensionMemberOfferStatus.Pending);
        }
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer[] Offers
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(Offers));
            return GetOffers().ToArray();
        }
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer[] Pending
    {
        get
        {
            Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(Pending));
            return GetOffers()
                .Where(offer => offer.Status == ReflectionScriptExtensionMemberOfferStatus.Pending)
                .ToArray();
        }
    }

    private void Require(ReflectionScriptForeignHelperAccess capability, string memberName)
    {
        if (!this.accessPolicy.CanUseForeignHelper(this.host, capability))
        {
            throw new InvalidOperationException("Access denied: host.emReceptor." + memberName);
        }
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer GetLatest()
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(GetLatest));
        return GetOffers()
            .OrderByDescending(offer => offer.ReceivedAt)
            .FirstOrDefault();
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer GetLatestPending()
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(GetLatestPending));
        return GetOffers()
            .Where(offer => offer.Status == ReflectionScriptExtensionMemberOfferStatus.Pending)
            .OrderByDescending(offer => offer.ReceivedAt)
            .FirstOrDefault();
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer FindByMember(string name)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(FindByMember));
        return GetOffers()
            .OrderByDescending(offer => offer.ReceivedAt)
            .FirstOrDefault(offer => offer.HasMember(name));
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer FindPendingByMember(string name)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(FindPendingByMember));
        return GetOffers()
            .Where(offer => offer.Status == ReflectionScriptExtensionMemberOfferStatus.Pending)
            .OrderByDescending(offer => offer.ReceivedAt)
            .FirstOrDefault(offer => offer.HasMember(name));
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer FindImportableByMember(string name)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(FindImportableByMember));
        return GetOffers()
            .Where(offer => offer.Status == ReflectionScriptExtensionMemberOfferStatus.Pending)
            .OrderByDescending(offer => offer.ReceivedAt)
            .FirstOrDefault(offer => offer.CanImport(name));
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer FindTrialableByMember(string name)
    {
        return FindTrialableByMember(name, allowCompatibilityOverride: false);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer FindTrialableByMember(string name, bool allowCompatibilityOverride)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(FindTrialableByMember));
        return GetOffers()
            .Where(offer => offer.Status == ReflectionScriptExtensionMemberOfferStatus.Pending)
            .OrderByDescending(offer => offer.ReceivedAt)
            .FirstOrDefault(offer => offer.CanTryRun(name, allowCompatibilityOverride));
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer[] GetImportableOffers()
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(GetImportableOffers));
        return GetOffers()
            .Where(offer => offer.Status == ReflectionScriptExtensionMemberOfferStatus.Pending)
            .Where(offer => (offer.PreviewItems ?? []).Any(item => item.CanImport))
            .OrderByDescending(offer => offer.ReceivedAt)
            .ToArray();
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer[] GetTrialableOffers()
    {
        return GetTrialableOffers(allowCompatibilityOverride: false);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer[] GetTrialableOffers(bool allowCompatibilityOverride)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(GetTrialableOffers));
        return GetOffers()
            .Where(offer => offer.Status == ReflectionScriptExtensionMemberOfferStatus.Pending)
            .Where(offer => (offer.PreviewItems ?? []).Any(item =>
                item.CanImport
                || (allowCompatibilityOverride
                    && item.Action == ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType)))
            .OrderByDescending(offer => offer.ReceivedAt)
            .ToArray();
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer ReceiveClone(DynMember member)
    {
        return ReceiveClone(member, "");
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer ReceiveClone(DynMember member, string note)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorReceive, nameof(ReceiveClone));
        return ReceivePairs(
            member is null
                ? [new KeyValuePair<string, DynMember>("", null)]
                : [new KeyValuePair<string, DynMember>(member.Name, member)],
            "",
            "",
            note);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer ReceiveClones(object members)
    {
        return ReceiveClones(members, "");
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer ReceiveClones(object members, string note)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorReceive, nameof(ReceiveClones));
        return ReceivePairs(CreateMemberPairs(members), "", "", note);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer ReceiveFrom(DynHost sourceHost, string name)
    {
        return ReceiveFrom(sourceHost, name, "");
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer ReceiveFrom(DynHost sourceHost, string name, string note)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorReceive, nameof(ReceiveFrom));
        if (sourceHost is null || string.IsNullOrWhiteSpace(name))
        {
            return ReceivePairs(
                [new KeyValuePair<string, DynMember>(name ?? "", null)],
                sourceHost?.HostId.ToString() ?? "",
                sourceHost?.DataType?.FullName ?? "",
                string.IsNullOrWhiteSpace(note) ? "Source host or member name is missing." : note);
        }

        ReflectionScriptExtensionMemberInspector targetInspector = new(this.host, this.accessPolicy);
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] previews = targetInspector.PreviewWithDependencies(sourceHost, name);
        KeyValuePair<string, DynMember>[] pairs = previews
            .Select(item => new KeyValuePair<string, DynMember>(item.Key ?? "", item.Member))
            .ToArray();
        ReflectionScriptExtensionMemberOffer offer = ReceivePairs(
            pairs,
            sourceHost.HostId.ToString(),
            sourceHost.DataType?.FullName ?? "",
            note);
        offer.PreviewItems = previews;
        offer.Report = targetInspector.GetPreviewReport(previews);
        offer.StorePreviewSnapshot();
        return offer;
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer Get(string offerId)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(Get));
        return TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer) ? offer : null;
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer Get(Guid offerId)
    {
        return Get(offerId.ToString());
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerSharePreviewItem[] Preview(string offerId)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(Preview));
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            throw new InvalidOperationException("EM receptor offer not found: " + offerId);
        }

        ReflectionScriptExtensionMemberPeerSharePreviewItem[] preview = this.peerShareService
            .PreviewImportExtensionMembers(this.host, offer.CreatePairs(), this.accessPolicy)
            .ToArray();
        offer.PreviewItems = preview;
        offer.Report = this.peerShareService.CreateImportPreviewReport(preview);
        return preview;
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerSharePreviewItem[] Preview(Guid offerId)
    {
        return Preview(offerId.ToString());
    }

    [PeerAccessibleDyn]
    public string GetReport(string offerId)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(GetReport));
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            return "";
        }

        if (string.IsNullOrWhiteSpace(offer.Report))
        {
            Preview(offerId);
        }

        return offer.Report ?? "";
    }

    [PeerAccessibleDyn]
    public string GetReport(Guid offerId)
    {
        return GetReport(offerId.ToString());
    }

    [PeerAccessibleDyn]
    public string GetSafetyReport(string offerId)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(GetSafetyReport));
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            return "";
        }

        ReflectionScriptExtensionMemberPeerSharePreviewItem[] preview = Preview(offerId);
        return this.peerShareService.CreateSafetyPreviewReport(preview);
    }

    [PeerAccessibleDyn]
    public string GetSafetyReport(Guid offerId)
    {
        return GetSafetyReport(offerId.ToString());
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOfferCompatibilitySummary GetCompatibilitySummary(string offerId)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(GetCompatibilitySummary));
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            return ReflectionScriptExtensionMemberOfferCompatibilitySummary.Empty("EM receptor offer not found: " + offerId);
        }

        Preview(offerId);
        return offer.GetCompatibilitySummary();
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOfferCompatibilitySummary GetCompatibilitySummary(Guid offerId)
    {
        return GetCompatibilitySummary(offerId.ToString());
    }

    [PeerAccessibleDyn]
    public ReflectionScriptSafetyResult CheckSafety(string offerId)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(CheckSafety));
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            return ReflectionScriptSafetyAnalyzer.Default.CheckMembers(
                this.host,
                [new KeyValuePair<string, DynMember>("", null)],
                this.accessPolicy);
        }

        return ReflectionScriptSafetyAnalyzer.Default.CheckMembers(
            this.host,
            offer.CreatePairs(),
            this.accessPolicy);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptSafetyResult CheckSafety(Guid offerId)
    {
        return CheckSafety(offerId.ToString());
    }

    [PeerAccessibleDyn]
    public int RefreshAllPreviews()
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect, nameof(RefreshAllPreviews));
        int count = 0;
        foreach (ReflectionScriptExtensionMemberOffer offer in GetOffers().ToArray())
        {
            if (offer.Status != ReflectionScriptExtensionMemberOfferStatus.Pending)
            {
                continue;
            }

            Preview(offer.OfferId);
            count++;
        }

        return count;
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer PassTo(DynHost targetHost, string offerId)
    {
        return PassTo(targetHost, offerId, "");
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer PassTo(DynHost targetHost, Guid offerId)
    {
        return PassTo(targetHost, offerId.ToString(), "");
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer PassTo(DynHost targetHost, string offerId, string note)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorManage, nameof(PassTo));
        ArgumentNullException.ThrowIfNull(targetHost);
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            throw new InvalidOperationException("EM receptor offer not found: " + offerId);
        }

        ReflectionScriptAccessPolicy targetPolicy = ReflectionScriptAccessPolicy.TryGetHostAccessPolicy(
            targetHost,
            out ReflectionScriptAccessPolicy attachedPolicy)
            ? attachedPolicy
            : this.accessPolicy;
        if (!targetPolicy.CanUseForeignHelper(targetHost, ReflectionScriptForeignHelperAccess.ReceptorReceive))
        {
            throw new InvalidOperationException("Access denied: target host.emReceptor.ReceiveClone");
        }

        ReflectionScriptExtensionMemberReceptor targetReceptor = new(targetHost, targetPolicy);
        return targetReceptor.ReceivePairs(
            offer.CreatePairs(),
            offer.SourceHostId,
            offer.SourceHostTypeName,
            string.IsNullOrWhiteSpace(note) ? offer.Note : note);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOffer PassTo(DynHost targetHost, Guid offerId, string note)
    {
        return PassTo(targetHost, offerId.ToString(), note);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerShareResult Accept(string offerId)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorAccept, nameof(Accept));
        return AcceptCore(offerId, allowIncompatibleDataType: false);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerShareResult Accept(Guid offerId)
    {
        return Accept(offerId.ToString());
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerShareResult AcceptWithCompatibilityOverride(string offerId)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorAccept, nameof(AcceptWithCompatibilityOverride));
        return AcceptCore(offerId, allowIncompatibleDataType: true);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerShareResult AcceptWithCompatibilityOverride(Guid offerId)
    {
        return AcceptWithCompatibilityOverride(offerId.ToString());
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRun(string offerId, string memberName)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial, nameof(TryRun));
        return TryRunCore(offerId, memberName, [], allowIncompatibleDataType: false);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRun(Guid offerId, string memberName)
    {
        return TryRun(offerId.ToString(), memberName);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRun(string offerId, string memberName, object arg1)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial, nameof(TryRun));
        return TryRunCore(offerId, memberName, [arg1], allowIncompatibleDataType: false);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRun(string offerId, string memberName, object arg1, object arg2)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial, nameof(TryRun));
        return TryRunCore(offerId, memberName, [arg1, arg2], allowIncompatibleDataType: false);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRunArgs(string offerId, string memberName, object args)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial, nameof(TryRunArgs));
        return TryRunCore(offerId, memberName, CreateTrialArgs(args), allowIncompatibleDataType: false);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRunArgs(Guid offerId, string memberName, object args)
    {
        return TryRunArgs(offerId.ToString(), memberName, args);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRunWithCompatibilityOverride(string offerId, string memberName)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial, nameof(TryRunWithCompatibilityOverride));
        return TryRunCore(offerId, memberName, [], allowIncompatibleDataType: true);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRunWithCompatibilityOverride(Guid offerId, string memberName)
    {
        return TryRunWithCompatibilityOverride(offerId.ToString(), memberName);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRunWithCompatibilityOverride(string offerId, string memberName, object arg1)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial, nameof(TryRunWithCompatibilityOverride));
        return TryRunCore(offerId, memberName, [arg1], allowIncompatibleDataType: true);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRunWithCompatibilityOverride(string offerId, string memberName, object arg1, object arg2)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial, nameof(TryRunWithCompatibilityOverride));
        return TryRunCore(offerId, memberName, [arg1, arg2], allowIncompatibleDataType: true);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRunArgsWithCompatibilityOverride(string offerId, string memberName, object args)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial, nameof(TryRunArgsWithCompatibilityOverride));
        return TryRunCore(offerId, memberName, CreateTrialArgs(args), allowIncompatibleDataType: true);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult TryRunArgsWithCompatibilityOverride(Guid offerId, string memberName, object args)
    {
        return TryRunArgsWithCompatibilityOverride(offerId.ToString(), memberName, args);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialAcceptResult TryAcceptAfterTrial(string offerId, string memberName, object args)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial | ReflectionScriptForeignHelperAccess.ReceptorAccept, nameof(TryAcceptAfterTrial));
        return TryAcceptAfterTrialCore(offerId, memberName, args, allowIncompatibleDataType: false, rejectOnFailure: false);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialAcceptResult TryAcceptAfterTrial(Guid offerId, string memberName, object args)
    {
        return TryAcceptAfterTrial(offerId.ToString(), memberName, args);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialAcceptResult TryAcceptAfterTrial(string offerId, string memberName, object args, bool rejectOnFailure)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial | ReflectionScriptForeignHelperAccess.ReceptorAccept, nameof(TryAcceptAfterTrial));
        return TryAcceptAfterTrialCore(offerId, memberName, args, allowIncompatibleDataType: false, rejectOnFailure: rejectOnFailure);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialAcceptResult TryAcceptAfterTrial(Guid offerId, string memberName, object args, bool rejectOnFailure)
    {
        return TryAcceptAfterTrial(offerId.ToString(), memberName, args, rejectOnFailure);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialAcceptResult TryAcceptAfterTrialWithCompatibilityOverride(string offerId, string memberName, object args)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial | ReflectionScriptForeignHelperAccess.ReceptorAccept, nameof(TryAcceptAfterTrialWithCompatibilityOverride));
        return TryAcceptAfterTrialCore(offerId, memberName, args, allowIncompatibleDataType: true, rejectOnFailure: false);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialAcceptResult TryAcceptAfterTrialWithCompatibilityOverride(Guid offerId, string memberName, object args)
    {
        return TryAcceptAfterTrialWithCompatibilityOverride(offerId.ToString(), memberName, args);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialAcceptResult TryAcceptAfterTrialWithCompatibilityOverride(string offerId, string memberName, object args, bool rejectOnFailure)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorInspect | ReflectionScriptForeignHelperAccess.ReceptorTrial | ReflectionScriptForeignHelperAccess.ReceptorAccept, nameof(TryAcceptAfterTrialWithCompatibilityOverride));
        return TryAcceptAfterTrialCore(offerId, memberName, args, allowIncompatibleDataType: true, rejectOnFailure: rejectOnFailure);
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialAcceptResult TryAcceptAfterTrialWithCompatibilityOverride(Guid offerId, string memberName, object args, bool rejectOnFailure)
    {
        return TryAcceptAfterTrialWithCompatibilityOverride(offerId.ToString(), memberName, args, rejectOnFailure);
    }

    [PeerAccessibleDyn]
    public bool Reject(string offerId)
    {
        return Reject(offerId, "");
    }

    [PeerAccessibleDyn]
    public bool Reject(Guid offerId)
    {
        return Reject(offerId.ToString(), "");
    }

    [PeerAccessibleDyn]
    public bool Reject(string offerId, string reason)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorManage, nameof(Reject));
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            return false;
        }

        offer.Status = ReflectionScriptExtensionMemberOfferStatus.Rejected;
        offer.Note = reason ?? "";
        return true;
    }

    [PeerAccessibleDyn]
    public bool Reject(Guid offerId, string reason)
    {
        return Reject(offerId.ToString(), reason);
    }

    private ReflectionScriptExtensionMemberPeerShareResult AcceptCore(string offerId, bool allowIncompatibleDataType)
    {
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            throw new InvalidOperationException("EM receptor offer not found: " + offerId);
        }

        ReflectionScriptExtensionMemberPeerSharePreviewItem[] preview = Preview(offerId);
        ReflectionScriptExtensionMemberPeerShareResult result = allowIncompatibleDataType
            ? this.peerShareService.ImportPublicExtensionMembersDetailed(
                this.host,
                offer.CreatePairs(),
                this.accessPolicy,
                replacePublicExisting: true,
                allowIncompatibleDataType: true)
            : this.peerShareService.ImportSelectedPeerShareItems(
                this.host,
                preview,
                this.accessPolicy);
        offer.Status = result.ImportedCount > 0
            ? ReflectionScriptExtensionMemberOfferStatus.Accepted
            : ReflectionScriptExtensionMemberOfferStatus.Failed;
        offer.Result = result;
        offer.Report = this.peerShareService.CreateImportPreviewReport(preview)
            + (allowIncompatibleDataType
                ? Environment.NewLine
                    + "Compatibility override imports: "
                    + result.CompatibilityOverrideCount
                    + ". Runtime may still fail if script uses unavailable data members."
                : "");
        return result;
    }

    private ReflectionScriptExtensionMemberTrialAcceptResult TryAcceptAfterTrialCore(
        string offerId,
        string memberName,
        object args,
        bool allowIncompatibleDataType,
        bool rejectOnFailure)
    {
        ReflectionScriptExtensionMemberTrialResult trial = TryRunCore(
            offerId,
            memberName,
            CreateTrialArgs(args),
            allowIncompatibleDataType);
        if (!trial.Success)
        {
            bool rejected = false;
            ReflectionScriptExtensionMemberOffer failedOffer = null;
            if (rejectOnFailure && TryFindOffer(offerId, out failedOffer))
            {
                failedOffer.Status = ReflectionScriptExtensionMemberOfferStatus.Rejected;
                failedOffer.Note = trial.ErrorMessage ?? "";
                rejected = true;
            }

            ReflectionScriptExtensionMemberTrialAcceptResult failedDecision =
                ReflectionScriptExtensionMemberTrialAcceptResult.FromTrialFailure(trial, rejected);
            RecordDecision(failedOffer ?? GetOfferOrDefault(offerId), failedDecision);
            return failedDecision;
        }

        try
        {
            ReflectionScriptExtensionMemberPeerShareResult acceptResult = AcceptCore(offerId, allowIncompatibleDataType);
            ReflectionScriptExtensionMemberTrialAcceptResult decision =
                ReflectionScriptExtensionMemberTrialAcceptResult.FromAccepted(trial, acceptResult);
            RecordDecision(GetOfferOrDefault(offerId), decision);
            return decision;
        }
        catch (Exception ex)
        {
            ReflectionScriptExtensionMemberTrialAcceptResult decision =
                ReflectionScriptExtensionMemberTrialAcceptResult.AcceptFailed(trial, ex.Message);
            RecordDecision(GetOfferOrDefault(offerId), decision);
            return decision;
        }
    }

    private ReflectionScriptExtensionMemberOffer GetOfferOrDefault(string offerId)
    {
        return TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer) ? offer : null;
    }

    private ReflectionScriptExtensionMemberTrialResult TryRunCore(
        string offerId,
        string memberName,
        object[] args,
        bool allowIncompatibleDataType)
    {
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            return ReflectionScriptExtensionMemberTrialResult.Fail("EM receptor offer not found: " + offerId);
        }

        if (string.IsNullOrWhiteSpace(memberName))
        {
            return RecordTrial(offer, ApplyTrialContext(
                ReflectionScriptExtensionMemberTrialResult.Fail("Trial member name is required."),
                offer,
                null,
                memberName,
                args,
                allowIncompatibleDataType));
        }

        string requestedKey = ResolveOfferMemberKey(offer, memberName);
        if (string.IsNullOrWhiteSpace(requestedKey))
        {
            return RecordTrial(offer, ApplyTrialContext(
                ReflectionScriptExtensionMemberTrialResult.Fail("Offer does not contain member: " + memberName),
                offer,
                null,
                memberName,
                args,
                allowIncompatibleDataType));
        }

        ReflectionScriptExtensionMemberPeerSharePreviewItem[] preview = Preview(offerId);
        ReflectionScriptExtensionMemberPeerSharePreviewItem requestedPreview = preview.FirstOrDefault(item =>
            string.Equals(item.Key, requestedKey, StringComparison.Ordinal));
        if (requestedPreview is null)
        {
            return RecordTrial(offer, ApplyTrialContext(
                ReflectionScriptExtensionMemberTrialResult.Fail("Offer preview does not contain member: " + memberName),
                offer,
                null,
                memberName,
                args,
                allowIncompatibleDataType));
        }

        if (ShouldBlockTrialForSafety(this.host, this.accessPolicy, requestedPreview, out ReflectionScriptResult safetyError))
        {
            return RecordTrial(offer, ApplyTrialContext(
                ReflectionScriptExtensionMemberTrialResult.Fail(safetyError),
                offer,
                requestedPreview,
                memberName,
                args,
                allowIncompatibleDataType));
        }

        bool canTrial = requestedPreview.CanImport
            || (allowIncompatibleDataType
                && requestedPreview.Action == ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType);
        if (!canTrial)
        {
            return RecordTrial(
                offer,
                ApplyTrialContext(
                    ReflectionScriptExtensionMemberTrialResult.Fail(
                        "Trial member is not importable: " + requestedPreview.ActionText + ". " + (requestedPreview.Message ?? requestedPreview.DependencyStatus ?? "")),
                    offer,
                    requestedPreview,
                    memberName,
                    args,
                    allowIncompatibleDataType));
        }

        KeyValuePair<string, DynMember>[] offerPairs = offer.CreatePairs();
        ReflectionScriptExtensionMemberTrialOverlay overlay = CaptureTrialOverlay(this.host, offerPairs);
        try
        {
            ReflectionScriptExtensionMemberPeerShareResult importResult = this.peerShareService.ImportPublicExtensionMembersDetailed(
                this.host,
                offerPairs,
                this.accessPolicy,
                replacePublicExisting: true,
                allowIncompatibleDataType: allowIncompatibleDataType);
            ReflectionScriptExtensionMemberPeerShareResultItem importRow = importResult.Items?.FirstOrDefault(row =>
                string.Equals(row.Name, requestedKey, StringComparison.Ordinal)
                || string.Equals(row.LocalName, DynHost.GetExtensionMemberLocalName(requestedKey), StringComparison.Ordinal));
            if (importRow?.ErrorCode is ReflectionScriptResult.CodeExtensionMemberSafetyDenied or ReflectionScriptResult.CodeExtensionMemberSafetyUnknown)
            {
                return RecordTrial(offer, ApplyTrialContext(
                    ReflectionScriptExtensionMemberTrialResult.Fail(
                        ReflectionScriptResult.FromError(
                            importRow.Message,
                            errorKind: ReflectionScriptResult.KindPolicy,
                            errorCode: importRow.ErrorCode,
                            errorMember: importRow.LocalName),
                        importResult),
                    offer,
                    requestedPreview,
                    memberName,
                    args,
                    allowIncompatibleDataType));
            }

            if (!this.host.ExtensionMembers.TryGetValue(requestedKey, out DynMember member)
                || member is null)
            {
                return RecordTrial(offer, ApplyTrialContext(
                    ReflectionScriptExtensionMemberTrialResult.Fail("Trial import did not provide member: " + requestedKey, importResult),
                    offer,
                    requestedPreview,
                    memberName,
                    args,
                    allowIncompatibleDataType));
            }

            object value = member switch
            {
                DynProperty property => property.GetValue(this.host, args ?? []),
                DynMethod method => method.invoke(this.host, args ?? []),
                _ => throw new InvalidOperationException("Trial member is not runnable: " + requestedKey)
            };
            return RecordTrial(offer, ApplyTrialContext(
                ReflectionScriptExtensionMemberTrialResult.Ok(value, importResult),
                offer,
                requestedPreview,
                memberName,
                args,
                allowIncompatibleDataType));
        }
        catch (Exception ex)
        {
            ReflectionScriptResult error = ReflectionScriptResult.FromError(ex.Message);
            return RecordTrial(offer, ApplyTrialContext(
                ReflectionScriptExtensionMemberTrialResult.Fail(error),
                offer,
                requestedPreview,
                memberName,
                args,
                allowIncompatibleDataType));
        }
        finally
        {
            RestoreTrialOverlay(this.host, overlay);
        }
    }

    private static ReflectionScriptExtensionMemberTrialOverlay CaptureTrialOverlay(
        DynHost host,
        IEnumerable<KeyValuePair<string, DynMember>> offerPairs)
    {
        Dictionary<string, DynMember> originals = new(StringComparer.Ordinal);
        HashSet<string> missing = new(StringComparer.Ordinal);

        foreach (string key in (offerPairs ?? [])
            .Select(pair => pair.Key ?? pair.Value?.Name ?? "")
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Distinct(StringComparer.Ordinal))
        {
            if (host.ExtensionMembers.TryGetValue(key, out DynMember existing))
            {
                originals[key] = existing;
                continue;
            }

            missing.Add(key);
        }

        return new ReflectionScriptExtensionMemberTrialOverlay(originals, missing);
    }

    private static void RestoreTrialOverlay(
        DynHost host,
        ReflectionScriptExtensionMemberTrialOverlay overlay)
    {
        if (host is null || overlay is null)
        {
            return;
        }

        foreach (string key in overlay.MissingKeys)
        {
            host.ExtensionMembers.Remove(key);
        }

        foreach (KeyValuePair<string, DynMember> item in overlay.OriginalMembers)
        {
            host.ExtensionMembers[item.Key] = item.Value;
        }

        host.RebuildAttachedExtensionMembers();
    }

    private static ReflectionScriptExtensionMemberTrialResult RecordTrial(
        ReflectionScriptExtensionMemberOffer offer,
        ReflectionScriptExtensionMemberTrialResult result)
    {
        if (offer is not null)
        {
            offer.TrialCount++;
            offer.LastTrial = result;
            offer.LastTrialAt = DateTime.UtcNow;
            offer.LastTrialSuccess = result?.Success;
            offer.LastTrialReturnTypeName = result?.ReturnTypeName ?? "";
            offer.LastTrialReturnText = FormatTrialSummaryValue(result?.ReturnValue);
            offer.LastTrialErrorMessage = result?.ErrorMessage ?? "";
            offer.LastTrialReport = result?.Report ?? "";
        }

        return result;
    }

    private static ReflectionScriptExtensionMemberTrialResult ApplyTrialContext(
        ReflectionScriptExtensionMemberTrialResult result,
        ReflectionScriptExtensionMemberOffer offer,
        ReflectionScriptExtensionMemberPeerSharePreviewItem preview,
        string memberName,
        object[] args,
        bool allowIncompatibleDataType)
    {
        result ??= ReflectionScriptExtensionMemberTrialResult.Fail("");
        ReflectionScriptExtensionMemberOfferCompatibilitySummary compatibility = offer?.GetCompatibilitySummary()
            ?? ReflectionScriptExtensionMemberOfferCompatibilitySummary.Empty("No offer.");
        result.MemberName = DynHost.GetExtensionMemberLocalName(preview?.Key ?? memberName ?? "");
        result.Signature = preview?.Signature ?? "";
        result.DefaultParameterText = preview?.DefaultParameterText ?? "";
        result.DependencyStatus = preview?.DependencyStatus ?? "";
        result.SafetyStatus = preview?.SafetyStatus ?? "";
        result.SafetySummary = preview?.SafetySummary ?? "";
        result.SafetyProblemLocation = preview?.SafetyProblemLocation ?? "";
        result.SafetyProblemUsage = preview?.SafetyProblemUsage ?? "";
        result.SafetyProblemMessage = preview?.SafetyProblemMessage ?? "";
        result.CompatibilityStatus = compatibility.Status ?? "";
        result.CompatibilityMessage = compatibility.Message ?? "";
        result.SourceLength = preview?.SourceLength ?? 0;
        result.CanImport = preview?.CanImport ?? false;
        result.CanTryRun = preview is not null
            && (preview.CanImport
                || (allowIncompatibleDataType
                    && preview.Action == ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType));
        result.UsedCompatibilityOverride = allowIncompatibleDataType;
        result.WasLiveRun = result.CanTryRun;
        result.RestoredExtensionMemberOverlay = true;
        result.Warning = "Trial runs execute against the live host. Extension member overlay is restored, but script side effects on data, external systems, or referenced objects are not rolled back.";
        result.ArgumentTypesText = ReflectionScriptDynMemberFormatter.FormatActualArguments(args, FormatTypeName);
        if (!result.Success)
        {
            ApplyTrialDiagnostics(result, preview);
        }

        result.Report = CreateTrialReport(result);
        return result;
    }

    private static void ApplyTrialDiagnostics(
        ReflectionScriptExtensionMemberTrialResult result,
        ReflectionScriptExtensionMemberPeerSharePreviewItem preview)
    {
        if (result is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(preview?.DiagnosticKind)
            || !string.IsNullOrWhiteSpace(preview?.DiagnosticCode)
            || !string.IsNullOrWhiteSpace(preview?.DiagnosticMember))
        {
            result.ErrorKind = preview.DiagnosticKind ?? "";
            result.ErrorCode = preview.DiagnosticCode ?? "";
            result.ErrorMember = preview.DiagnosticMember ?? "";
        }

        if (!string.IsNullOrWhiteSpace(result.ErrorKind)
            && !string.IsNullOrWhiteSpace(result.ErrorCode))
        {
            return;
        }

        ReflectionScriptResult classified = ReflectionScriptResult.FromError(result.ErrorMessage ?? "");
        result.ErrorKind = string.IsNullOrWhiteSpace(result.ErrorKind)
            ? classified.ErrorKind ?? ""
            : result.ErrorKind;
        result.ErrorCode = string.IsNullOrWhiteSpace(result.ErrorCode)
            ? classified.ErrorCode ?? ""
            : result.ErrorCode;
        result.ErrorMember = string.IsNullOrWhiteSpace(result.ErrorMember)
            ? classified.ErrorMember ?? ""
            : result.ErrorMember;
    }

    private static string CreateTrialReport(ReflectionScriptExtensionMemberTrialResult result)
    {
        List<string> parts =
        [
            "Trial " + (result.Success ? "OK" : "Error"),
            "member=" + (string.IsNullOrWhiteSpace(result.MemberName) ? "(none)" : result.MemberName),
            "args=" + result.ArgumentTypesText,
            "canImport=" + result.CanImport,
            "canTryRun=" + result.CanTryRun,
            "liveRun=" + result.WasLiveRun,
            "overlayRestored=" + result.RestoredExtensionMemberOverlay,
            "compatibility=" + result.CompatibilityStatus,
            "dependency=" + result.DependencyStatus,
            "safety=" + (string.IsNullOrWhiteSpace(result.SafetyStatus) ? "n/a" : result.SafetyStatus),
            "sourceLength=" + result.SourceLength
        ];
        if (!string.IsNullOrWhiteSpace(result.Signature))
        {
            parts.Add("signature=" + result.Signature);
        }

        if (!string.IsNullOrWhiteSpace(result.DefaultParameterText))
        {
            parts.Add("defaults=" + result.DefaultParameterText);
        }

        if (!string.IsNullOrWhiteSpace(result.SafetyProblemLocation))
        {
            parts.Add("safetyLocation=" + result.SafetyProblemLocation);
        }

        if (!string.IsNullOrWhiteSpace(result.SafetyProblemUsage))
        {
            parts.Add("safetyUsage=" + result.SafetyProblemUsage);
        }

        parts.Add(result.Success
            ? "return=" + FormatTrialSummaryValue(result.ReturnValue)
            : "error=" + result.ErrorMessage);
        return string.Join(" | ", parts);
    }

    private static bool ShouldBlockTrialForSafety(
        DynHost host,
        ReflectionScriptAccessPolicy accessPolicy,
        ReflectionScriptExtensionMemberPeerSharePreviewItem preview,
        out ReflectionScriptResult error)
    {
        error = null;
        if (preview is null
            || !ReflectionScriptAccessPolicy.IsForeignHost(host)
            || accessPolicy?.RequireSafeReflectionScriptForForeignExtensionMembers != true)
        {
            return false;
        }

        bool denied = string.Equals(preview.SafetyStatus, ReflectionScriptSafetyStatus.Denied.ToString(), StringComparison.Ordinal);
        bool unknown = string.Equals(preview.SafetyStatus, ReflectionScriptSafetyStatus.Unknown.ToString(), StringComparison.Ordinal);
        if (!denied && !unknown)
        {
            return false;
        }

        string location = string.IsNullOrWhiteSpace(preview.SafetyProblemLocation)
            ? ""
            : " at " + preview.SafetyProblemLocation;
        string usage = string.IsNullOrWhiteSpace(preview.SafetyProblemUsage)
            ? ""
            : " usage '" + preview.SafetyProblemUsage + "'";
        string message = string.IsNullOrWhiteSpace(preview.SafetyProblemMessage)
            ? preview.SafetySummary
            : preview.SafetyProblemMessage;
        string status = denied ? "denied" : "unknown";
        error = ReflectionScriptResult.FromError(
            "ReflectionScript safety trial preflight "
            + status
            + location
            + usage
            + ": "
            + message,
            errorKind: ReflectionScriptResult.KindPolicy,
            errorCode: denied
                ? ReflectionScriptResult.CodeExtensionMemberSafetyDenied
                : ReflectionScriptResult.CodeExtensionMemberSafetyUnknown,
            errorMember: DynHost.GetExtensionMemberLocalName(preview.Key ?? ""));
        return true;
    }

    private static string FormatTypeName(Type type)
    {
        return type?.Name ?? "object";
    }

    private static ReflectionScriptExtensionMemberTrialAcceptResult RecordDecision(
        ReflectionScriptExtensionMemberOffer offer,
        ReflectionScriptExtensionMemberTrialAcceptResult result)
    {
        if (offer is not null)
        {
            offer.LastDecisionAt = DateTime.UtcNow;
            offer.LastDecisionStatus = result?.Status ?? "";
            offer.LastDecisionTrialSucceeded = result?.TrialSucceeded;
            offer.LastDecisionAccepted = result?.Accepted;
            offer.LastDecisionRejected = result?.Rejected;
            offer.LastDecisionImportedCount = result?.ImportedCount ?? 0;
            offer.LastDecisionErrorMessage = result?.ErrorMessage ?? "";
        }

        return result;
    }

    private static string FormatTrialSummaryValue(object value)
    {
        string text = value?.ToString() ?? "null";
        return text.Length <= MaxTrialSummaryTextLength
            ? text
            : text[..MaxTrialSummaryTextLength] + "...";
    }

    private static string ResolveOfferMemberKey(ReflectionScriptExtensionMemberOffer offer, string memberName)
    {
        ReflectionScriptExtensionMemberOfferMember exact = offer.Members?.FirstOrDefault(member =>
            string.Equals(member.Key, memberName, StringComparison.Ordinal));
        if (exact is not null)
        {
            return exact.Key;
        }

        ReflectionScriptExtensionMemberOfferMember local = offer.Members?.FirstOrDefault(member =>
            string.Equals(DynHost.GetExtensionMemberLocalName(member.Key), memberName, StringComparison.Ordinal));
        return local?.Key;
    }

    [PeerAccessibleDyn]
    public bool Remove(string offerId)
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorManage, nameof(Remove));
        if (!TryFindOffer(offerId, out ReflectionScriptExtensionMemberOffer offer))
        {
            return false;
        }

        return GetOffers().Remove(offer);
    }

    [PeerAccessibleDyn]
    public bool Remove(Guid offerId)
    {
        return Remove(offerId.ToString());
    }

    [PeerAccessibleDyn]
    public void Clear()
    {
        Require(ReflectionScriptForeignHelperAccess.ReceptorManage, nameof(Clear));
        GetOffers().Clear();
    }

    private ReflectionScriptExtensionMemberOffer ReceivePairs(
        IEnumerable<KeyValuePair<string, DynMember>> pairs,
        string sourceHostId,
        string sourceHostTypeName,
        string note)
    {
        ReflectionScriptExtensionMemberOffer offer = new()
        {
            SourceHostId = sourceHostId ?? "",
            SourceHostTypeName = sourceHostTypeName ?? "",
            Note = note ?? "",
            Members = CloneOfferMembers(pairs).ToList()
        };
        offer.PreviewItems = this.peerShareService.PreviewImportExtensionMembers(
            this.host,
            offer.CreatePairs(),
            this.accessPolicy).ToArray();
        offer.Report = this.peerShareService.CreateImportPreviewReport(offer.PreviewItems);
        offer.StorePreviewSnapshot();
        GetOffers().Add(offer);
        return offer;
    }

    private List<ReflectionScriptExtensionMemberOffer> GetOffers()
    {
        if (this.host.Attachments.TryGetValue(AttachmentKey, out object value)
            && value is List<ReflectionScriptExtensionMemberOffer> offers)
        {
            return offers;
        }

        offers = [];
        this.host.Attachments[AttachmentKey] = offers;
        return offers;
    }

    private bool TryFindOffer(string offerId, out ReflectionScriptExtensionMemberOffer offer)
    {
        offer = null;
        if (string.IsNullOrWhiteSpace(offerId))
        {
            return false;
        }

        return Guid.TryParse(offerId, out Guid id) && TryFindOffer(id, out offer);
    }

    private bool TryFindOffer(Guid offerId, out ReflectionScriptExtensionMemberOffer offer)
    {
        offer = GetOffers().FirstOrDefault(item => item.OfferId == offerId);
        return offer is not null;
    }

    private static IEnumerable<ReflectionScriptExtensionMemberOfferMember> CloneOfferMembers(
        IEnumerable<KeyValuePair<string, DynMember>> pairs)
    {
        foreach (KeyValuePair<string, DynMember> pair in pairs ?? [])
        {
            yield return new ReflectionScriptExtensionMemberOfferMember
            {
                Key = pair.Key ?? pair.Value?.Name ?? "",
                Member = pair.Value is null ? null : global::AutoWin.SerializeExt.DeepClone(pair.Value)
            };
        }
    }

    private static KeyValuePair<string, DynMember>[] CreateMemberPairs(object members)
    {
        if (members is null)
        {
            return [new KeyValuePair<string, DynMember>("", null)];
        }

        if (members is DynMember member)
        {
            return [new KeyValuePair<string, DynMember>(member.Name, member)];
        }

        if (members is System.Collections.IEnumerable enumerable && members is not string)
        {
            List<KeyValuePair<string, DynMember>> pairs = [];
            foreach (object item in enumerable)
            {
                pairs.Add(item is DynMember itemMember
                    ? new KeyValuePair<string, DynMember>(itemMember.Name, itemMember)
                    : new KeyValuePair<string, DynMember>("", null));
            }

            return pairs.ToArray();
        }

        return [new KeyValuePair<string, DynMember>("", null)];
    }

    private static object[] CreateTrialArgs(object args)
    {
        if (args is null)
        {
            return [];
        }

        if (args is object[] array)
        {
            return array;
        }

        if (args is System.Collections.IEnumerable enumerable && args is not string)
        {
            List<object> values = [];
            foreach (object item in enumerable)
            {
                values.Add(item);
            }

            return values.ToArray();
        }

        return [args];
    }
}

public enum ReflectionScriptExtensionMemberOfferStatus
{
    Pending,
    Accepted,
    Rejected,
    Failed
}

internal sealed record ReflectionScriptExtensionMemberTrialOverlay(
    Dictionary<string, DynMember> OriginalMembers,
    HashSet<string> MissingKeys);

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberTrialResult
{
    [PeerAccessibleDyn]
    public bool Success { get; set; }

    [PeerAccessibleDyn]
    public object ReturnValue { get; set; }

    [PeerAccessibleDyn]
    public string ErrorMessage { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorKind { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorCode { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorMember { get; set; } = "";

    [PeerAccessibleDyn]
    public bool WasLiveRun { get; set; }

    [PeerAccessibleDyn]
    public bool RestoredExtensionMemberOverlay { get; set; }

    [PeerAccessibleDyn]
    public string Warning { get; set; } = "";

    [PeerAccessibleDyn]
    public int ImportedCount { get; set; }

    [PeerAccessibleDyn]
    public int CompatibilityOverrideCount { get; set; }

    [PeerAccessibleDyn]
    public int SkippedIncompatibleDataTypeCount { get; set; }

    [PeerAccessibleDyn]
    public string ReturnTypeName => this.ReturnValue?.GetType().FullName ?? "null";

    [PeerAccessibleDyn]
    public string MemberName { get; set; } = "";

    [PeerAccessibleDyn]
    public string Signature { get; set; } = "";

    [PeerAccessibleDyn]
    public string DefaultParameterText { get; set; } = "";

    [PeerAccessibleDyn]
    public string DependencyStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetySummary { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyProblemLocation { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyProblemUsage { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyProblemMessage { get; set; } = "";

    [PeerAccessibleDyn]
    public string CompatibilityStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string CompatibilityMessage { get; set; } = "";

    [PeerAccessibleDyn]
    public int SourceLength { get; set; }

    [PeerAccessibleDyn]
    public bool CanImport { get; set; }

    [PeerAccessibleDyn]
    public bool CanTryRun { get; set; }

    [PeerAccessibleDyn]
    public bool UsedCompatibilityOverride { get; set; }

    [PeerAccessibleDyn]
    public string ArgumentTypesText { get; set; } = "";

    [PeerAccessibleDyn]
    public string Report { get; set; } = "";

    public static ReflectionScriptExtensionMemberTrialResult Ok(
        object value,
        ReflectionScriptExtensionMemberPeerShareResult importResult)
    {
        return new ReflectionScriptExtensionMemberTrialResult
        {
            Success = true,
            ReturnValue = value,
            ImportedCount = importResult?.ImportedCount ?? 0,
            CompatibilityOverrideCount = importResult?.CompatibilityOverrideCount ?? 0,
            SkippedIncompatibleDataTypeCount = importResult?.SkippedIncompatibleDataTypeCount ?? 0
        };
    }

    public static ReflectionScriptExtensionMemberTrialResult Fail(
        string message,
        ReflectionScriptExtensionMemberPeerShareResult importResult = null)
    {
        ReflectionScriptResult classified = ReflectionScriptResult.FromError(message ?? "");
        return new ReflectionScriptExtensionMemberTrialResult
        {
            Success = false,
            ErrorMessage = message ?? "",
            ErrorKind = classified.ErrorKind ?? "",
            ErrorCode = classified.ErrorCode ?? "",
            ErrorMember = classified.ErrorMember ?? "",
            ImportedCount = importResult?.ImportedCount ?? 0,
            CompatibilityOverrideCount = importResult?.CompatibilityOverrideCount ?? 0,
            SkippedIncompatibleDataTypeCount = importResult?.SkippedIncompatibleDataTypeCount ?? 0
        };
    }

    public static ReflectionScriptExtensionMemberTrialResult Fail(
        ReflectionScriptResult result,
        ReflectionScriptExtensionMemberPeerShareResult importResult = null)
    {
        result ??= ReflectionScriptResult.FromError("");
        return new ReflectionScriptExtensionMemberTrialResult
        {
            Success = false,
            ErrorMessage = result.ErrorMessage ?? "",
            ErrorKind = result.ErrorKind ?? "",
            ErrorCode = result.ErrorCode ?? "",
            ErrorMember = result.ErrorMember ?? "",
            ImportedCount = importResult?.ImportedCount ?? 0,
            CompatibilityOverrideCount = importResult?.CompatibilityOverrideCount ?? 0,
            SkippedIncompatibleDataTypeCount = importResult?.SkippedIncompatibleDataTypeCount ?? 0
        };
    }
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberTrialAcceptResult
{
    [PeerAccessibleDyn]
    public bool TrialSucceeded { get; set; }

    [PeerAccessibleDyn]
    public bool Accepted { get; set; }

    [PeerAccessibleDyn]
    public bool Rejected { get; set; }

    [PeerAccessibleDyn]
    public string Status { get; set; } = "";

    [PeerAccessibleDyn]
    public string ErrorMessage { get; set; } = "";

    [field: NonSerialized]
    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult Trial { get; set; }

    [field: NonSerialized]
    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerShareResult AcceptResult { get; set; }

    [PeerAccessibleDyn]
    public int ImportedCount => this.AcceptResult?.ImportedCount ?? 0;

    public static ReflectionScriptExtensionMemberTrialAcceptResult FromAccepted(
        ReflectionScriptExtensionMemberTrialResult trial,
        ReflectionScriptExtensionMemberPeerShareResult acceptResult)
    {
        return new ReflectionScriptExtensionMemberTrialAcceptResult
        {
            TrialSucceeded = true,
            Accepted = acceptResult?.ImportedCount > 0,
            Rejected = false,
            Status = acceptResult?.ImportedCount > 0 ? "accepted" : "not imported",
            Trial = trial,
            AcceptResult = acceptResult
        };
    }

    public static ReflectionScriptExtensionMemberTrialAcceptResult FromTrialFailure(
        ReflectionScriptExtensionMemberTrialResult trial,
        bool rejected)
    {
        return new ReflectionScriptExtensionMemberTrialAcceptResult
        {
            TrialSucceeded = false,
            Accepted = false,
            Rejected = rejected,
            Status = rejected ? "rejected" : "pending",
            ErrorMessage = trial?.ErrorMessage ?? "",
            Trial = trial
        };
    }

    public static ReflectionScriptExtensionMemberTrialAcceptResult AcceptFailed(
        ReflectionScriptExtensionMemberTrialResult trial,
        string errorMessage)
    {
        return new ReflectionScriptExtensionMemberTrialAcceptResult
        {
            TrialSucceeded = true,
            Accepted = false,
            Rejected = false,
            Status = "accept failed",
            ErrorMessage = errorMessage ?? "",
            Trial = trial
        };
    }
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberOfferCompatibilitySummary
{
    [PeerAccessibleDyn]
    public int TotalCount { get; set; }

    [PeerAccessibleDyn]
    public int ImportableCount { get; set; }

    [PeerAccessibleDyn]
    public int BlockedCount { get; set; }

    [PeerAccessibleDyn]
    public int NewCount { get; set; }

    [PeerAccessibleDyn]
    public int ReplaceCount { get; set; }

    [PeerAccessibleDyn]
    public int IncompatibleDataTypeCount { get; set; }

    [PeerAccessibleDyn]
    public int BlockedDependencyCount { get; set; }

    [PeerAccessibleDyn]
    public int PrivateConflictCount { get; set; }

    [PeerAccessibleDyn]
    public int IncompatibleConflictCount { get; set; }

    [PeerAccessibleDyn]
    public int NonScriptCount { get; set; }

    [PeerAccessibleDyn]
    public int InvalidCount { get; set; }

    [PeerAccessibleDyn]
    public bool AllImportable => this.TotalCount > 0 && this.BlockedCount == 0;

    [PeerAccessibleDyn]
    public bool HasBlockedDataType => this.IncompatibleDataTypeCount > 0;

    [PeerAccessibleDyn]
    public bool HasBlockedDependency => this.BlockedDependencyCount > 0;

    [PeerAccessibleDyn]
    public bool HasConflict => this.PrivateConflictCount > 0 || this.IncompatibleConflictCount > 0;

    [PeerAccessibleDyn]
    public string Status { get; set; } = "";

    [PeerAccessibleDyn]
    public string Message { get; set; } = "";

    public static ReflectionScriptExtensionMemberOfferCompatibilitySummary Empty(string message)
    {
        return new ReflectionScriptExtensionMemberOfferCompatibilitySummary
        {
            Status = "empty",
            Message = message ?? ""
        };
    }

    public static ReflectionScriptExtensionMemberOfferCompatibilitySummary FromPreviewItems(
        IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> previewItems)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem[] items = previewItems?.ToArray() ?? [];
        ReflectionScriptExtensionMemberOfferCompatibilitySummary summary = new()
        {
            TotalCount = items.Length,
            ImportableCount = items.Count(item => item.CanImport),
            NewCount = CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.New),
            ReplaceCount = CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.Replace),
            IncompatibleDataTypeCount = CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType),
            BlockedDependencyCount = CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.BlockedDependency),
            PrivateConflictCount = CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipPrivateConflict),
            IncompatibleConflictCount = CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleConflict),
            NonScriptCount = CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.SkipNonScript),
            InvalidCount = CountAction(items, ReflectionScriptExtensionMemberPeerShareImportAction.Invalid)
        };
        summary.BlockedCount = summary.TotalCount - summary.ImportableCount;
        summary.Status = CreateStatus(summary);
        summary.Message = summary.Status + " (" + summary.ImportableCount + "/" + summary.TotalCount + " importable)";
        return summary;
    }

    private static int CountAction(
        IEnumerable<ReflectionScriptExtensionMemberPeerSharePreviewItem> items,
        ReflectionScriptExtensionMemberPeerShareImportAction action)
    {
        return items.Count(item => item.Action == action);
    }

    private static string CreateStatus(ReflectionScriptExtensionMemberOfferCompatibilitySummary summary)
    {
        if (summary.TotalCount == 0)
        {
            return "empty";
        }

        if (summary.BlockedCount == 0)
        {
            return "importable";
        }

        if (summary.IncompatibleDataTypeCount > 0)
        {
            return "blocked by data type";
        }

        if (summary.BlockedDependencyCount > 0)
        {
            return "blocked by dependency";
        }

        if (summary.HasConflict)
        {
            return "blocked by conflict";
        }

        if (summary.NonScriptCount > 0 || summary.InvalidCount > 0)
        {
            return "invalid or non-script";
        }

        return "blocked";
    }
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberOffer
{
    [PeerAccessibleDyn]
    public Guid OfferId { get; set; } = Guid.NewGuid();

    [PeerAccessibleDyn]
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

    [PeerAccessibleDyn]
    public string SourceHostId { get; set; } = "";

    [PeerAccessibleDyn]
    public string SourceHostTypeName { get; set; } = "";

    [PeerAccessibleDyn]
    public string Note { get; set; } = "";

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOfferStatus Status { get; set; } = ReflectionScriptExtensionMemberOfferStatus.Pending;

    [PeerAccessibleDyn]
    public List<ReflectionScriptExtensionMemberOfferMember> Members { get; set; } = [];

    [field: NonSerialized]
    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerSharePreviewItem[] PreviewItems { get; set; } = [];

    [PeerAccessibleDyn]
    public string Report { get; set; } = "";

    [field: NonSerialized]
    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberPeerShareResult Result { get; set; }

    [PeerAccessibleDyn]
    public int MemberCount => this.Members?.Count ?? 0;

    [PeerAccessibleDyn]
    public int TrialCount { get; set; }

    [PeerAccessibleDyn]
    public DateTime? LastTrialAt { get; set; }

    [PeerAccessibleDyn]
    public bool? LastTrialSuccess { get; set; }

    [PeerAccessibleDyn]
    public string LastTrialReturnTypeName { get; set; } = "";

    [PeerAccessibleDyn]
    public string LastTrialReturnText { get; set; } = "";

    [PeerAccessibleDyn]
    public string LastTrialErrorMessage { get; set; } = "";

    [PeerAccessibleDyn]
    public string LastTrialReport { get; set; } = "";

    [PeerAccessibleDyn]
    public string LastTrialSummary => this.LastTrialSuccess == true
        ? "OK: " + this.LastTrialReturnText
        : this.LastTrialSuccess == false
            ? "Error: " + this.LastTrialErrorMessage
            : "(none)";

    [PeerAccessibleDyn]
    public DateTime? LastDecisionAt { get; set; }

    [PeerAccessibleDyn]
    public string LastDecisionStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public bool? LastDecisionTrialSucceeded { get; set; }

    [PeerAccessibleDyn]
    public bool? LastDecisionAccepted { get; set; }

    [PeerAccessibleDyn]
    public bool? LastDecisionRejected { get; set; }

    [PeerAccessibleDyn]
    public int LastDecisionImportedCount { get; set; }

    [PeerAccessibleDyn]
    public string LastDecisionErrorMessage { get; set; } = "";

    [PeerAccessibleDyn]
    public string LastDecisionSummary => string.IsNullOrWhiteSpace(this.LastDecisionStatus)
        ? "(none)"
        : this.LastDecisionStatus
            + " | imported="
            + this.LastDecisionImportedCount
            + (string.IsNullOrWhiteSpace(this.LastDecisionErrorMessage) ? "" : " | " + this.LastDecisionErrorMessage);

    [field: NonSerialized]
    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberTrialResult LastTrial { get; set; }

    [PeerAccessibleDyn]
    public bool HasMember(string name)
    {
        return FindMember(name) is not null;
    }

    [PeerAccessibleDyn]
    public string[] GetMemberNames()
    {
        return (this.Members ?? [])
            .Select(member => ToLocalName(member.Key))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray();
    }

    [PeerAccessibleDyn]
    public string[] GetImportableMemberNames()
    {
        return (this.PreviewItems ?? [])
            .Where(item => item.CanImport)
            .Select(item => ToLocalName(item.Key))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray();
    }

    [PeerAccessibleDyn]
    public string[] GetBlockedMemberNames()
    {
        return (this.PreviewItems ?? [])
            .Where(item => !item.CanImport)
            .Select(item => ToLocalName(item.Key))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray();
    }

    [PeerAccessibleDyn]
    public string GetAction(string name)
    {
        return FindPreview(name)?.ActionText ?? "";
    }

    [PeerAccessibleDyn]
    public bool CanImport(string name)
    {
        return FindPreview(name)?.CanImport == true;
    }

    [PeerAccessibleDyn]
    public bool CanTryRun(string name)
    {
        return CanTryRun(name, allowCompatibilityOverride: false);
    }

    [PeerAccessibleDyn]
    public bool CanTryRun(string name, bool allowCompatibilityOverride)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem preview = FindPreview(name);
        return preview?.CanImport == true
            || (allowCompatibilityOverride
                && preview?.Action == ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType);
    }

    [PeerAccessibleDyn]
    public string GetBlockedReason(string name)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem preview = FindPreview(name);
        if (preview is null)
        {
            return HasMember(name)
                ? "Preview row not found."
                : "Offer does not contain member: " + name;
        }

        if (preview.CanImport)
        {
            return "";
        }

        return GetBlockedReason(preview);
    }

    [PeerAccessibleDyn]
    public string GetMemberSummary(string name)
    {
        ReflectionScriptExtensionMemberPeerSharePreviewItem preview = FindPreview(name);
        if (preview is null)
        {
            return HasMember(name)
                ? "member=" + ToLocalName(name) + " | preview=(missing)"
                : "member=" + ToLocalName(name) + " | missing";
        }

        return FormatPreviewSummary(
            preview,
            canTryRun: CanTryRun(name),
            canTryRunWithCompatibilityOverride: CanTryRun(name, allowCompatibilityOverride: true),
            blockedReason: GetBlockedReason(name));
    }

    [PeerAccessibleDyn]
    public string GetStoredMemberSummary(string name)
    {
        ReflectionScriptExtensionMemberOfferMember member = FindMember(name);
        if (member is null)
        {
            return "member=" + ToLocalName(name) + " | missing";
        }

        return !string.IsNullOrWhiteSpace(member.StoredSummary)
            ? member.StoredSummary
            : "member=" + (string.IsNullOrWhiteSpace(member.LocalName) ? ToLocalName(member.Key) : member.LocalName) + " | storedPreview=(missing)";
    }

    [PeerAccessibleDyn]
    public string GetTrialSummary()
    {
        return string.IsNullOrWhiteSpace(this.LastTrialReport)
            ? this.LastTrialSummary
            : this.LastTrialReport;
    }

    [PeerAccessibleDyn]
    public string GetTrialSummary(string name)
    {
        if (!HasMember(name))
        {
            return "Offer does not contain member: " + name;
        }

        return GetTrialSummary();
    }

    [PeerAccessibleDyn]
    public ReflectionScriptExtensionMemberOfferCompatibilitySummary GetCompatibilitySummary()
    {
        return ReflectionScriptExtensionMemberOfferCompatibilitySummary.FromPreviewItems(this.PreviewItems);
    }

    public KeyValuePair<string, DynMember>[] CreatePairs()
    {
        return (this.Members ?? [])
            .Select(member => new KeyValuePair<string, DynMember>(member.Key ?? "", member.Member))
            .ToArray();
    }

    internal void StorePreviewSnapshot()
    {
        foreach (ReflectionScriptExtensionMemberOfferMember member in this.Members ?? [])
        {
            member.LocalName = ToLocalName(member.Key);
            ReflectionScriptExtensionMemberPeerSharePreviewItem preview = (this.PreviewItems ?? [])
                .FirstOrDefault(item => IsNameMatch(item.Key, member.Key));
            if (preview is null)
            {
                member.StoredSummary = "member=" + member.LocalName + " | storedPreview=(missing)";
                continue;
            }

            string blockedReason = GetBlockedReason(preview);
            member.ActionText = preview.ActionText ?? "";
            member.CanImport = preview.CanImport;
            member.CanTryRun = preview.CanImport;
            member.CanTryRunWithCompatibilityOverride = preview.CanImport
                || preview.Action == ReflectionScriptExtensionMemberPeerShareImportAction.SkipIncompatibleDataType;
            member.Signature = preview.Signature ?? "";
            member.ReturnTypeName = preview.ReturnTypeName ?? "";
            member.ParameterText = preview.ParameterText ?? "";
            member.DefaultParameterText = preview.DefaultParameterText ?? "";
            member.DependencyStatus = preview.DependencyStatus ?? "";
            member.CompatibilityStatus = preview.CanImport
                ? "importable"
                : preview.ActionText ?? "";
            member.SafetyStatus = preview.SafetyStatus ?? "";
            member.SafetySummary = preview.SafetySummary ?? "";
            member.SafetyProblemLocation = preview.SafetyProblemLocation ?? "";
            member.SafetyProblemUsage = preview.SafetyProblemUsage ?? "";
            member.SafetyProblemMessage = preview.SafetyProblemMessage ?? "";
            member.SourceLength = preview.SourceLength;
            member.BlockedReason = blockedReason;
            member.StoredSummary = FormatPreviewSummary(
                preview,
                member.CanTryRun,
                member.CanTryRunWithCompatibilityOverride,
                blockedReason);
        }
    }

    private ReflectionScriptExtensionMemberOfferMember FindMember(string name)
    {
        return (this.Members ?? []).FirstOrDefault(member => IsNameMatch(member.Key, name));
    }

    private ReflectionScriptExtensionMemberPeerSharePreviewItem FindPreview(string name)
    {
        return (this.PreviewItems ?? []).FirstOrDefault(item => IsNameMatch(item.Key, name));
    }

    private static string FormatPreviewSummary(
        ReflectionScriptExtensionMemberPeerSharePreviewItem preview,
        bool canTryRun,
        bool canTryRunWithCompatibilityOverride,
        string blockedReason)
    {
        List<string> parts =
        [
            "member=" + ToLocalName(preview.Key),
            "action=" + preview.ActionText,
            "canImport=" + preview.CanImport,
            "canTryRun=" + canTryRun,
            "canTryRunOverride=" + canTryRunWithCompatibilityOverride,
            "dependency=" + (preview.DependencyStatus ?? ""),
            "safety=" + (string.IsNullOrWhiteSpace(preview.SafetyStatus) ? "n/a" : preview.SafetyStatus),
            "sourceLength=" + preview.SourceLength
        ];
        if (!string.IsNullOrWhiteSpace(preview.Signature))
        {
            parts.Add("signature=" + preview.Signature);
        }

        if (!string.IsNullOrWhiteSpace(preview.DefaultParameterText))
        {
            parts.Add("defaults=" + preview.DefaultParameterText);
        }

        if (!string.IsNullOrWhiteSpace(blockedReason))
        {
            parts.Add("blockedReason=" + blockedReason);
        }

        if (!string.IsNullOrWhiteSpace(preview.SafetyProblemLocation))
        {
            parts.Add("safetyLocation=" + preview.SafetyProblemLocation);
        }

        if (!string.IsNullOrWhiteSpace(preview.SafetyProblemUsage))
        {
            parts.Add("safetyUsage=" + preview.SafetyProblemUsage);
        }

        return string.Join(" | ", parts);
    }

    private static string GetBlockedReason(ReflectionScriptExtensionMemberPeerSharePreviewItem preview)
    {
        if (preview is null || preview.CanImport)
        {
            return "";
        }

        return !string.IsNullOrWhiteSpace(preview.Message)
            ? preview.Message
            : !string.IsNullOrWhiteSpace(preview.DependencyStatus)
                ? preview.DependencyStatus
                : preview.ActionText;
    }

    private static bool IsNameMatch(string key, string name)
    {
        return string.Equals(key, name, StringComparison.Ordinal)
            || string.Equals(ToLocalName(key), name, StringComparison.Ordinal);
    }

    private static string ToLocalName(string key)
    {
        return DynHost.GetExtensionMemberLocalName(key ?? "");
    }
}

[Serializable]
[PeerAccessibleDyn]
public sealed class ReflectionScriptExtensionMemberOfferMember
{
    [PeerAccessibleDyn]
    public string Key { get; set; } = "";

    [PeerAccessibleDyn]
    public string LocalName { get; set; } = "";

    [PeerAccessibleDyn]
    public string ActionText { get; set; } = "";

    [PeerAccessibleDyn]
    public bool CanImport { get; set; }

    [PeerAccessibleDyn]
    public bool CanTryRun { get; set; }

    [PeerAccessibleDyn]
    public bool CanTryRunWithCompatibilityOverride { get; set; }

    [PeerAccessibleDyn]
    public string Signature { get; set; } = "";

    [PeerAccessibleDyn]
    public string ReturnTypeName { get; set; } = "";

    [PeerAccessibleDyn]
    public string ParameterText { get; set; } = "";

    [PeerAccessibleDyn]
    public string DefaultParameterText { get; set; } = "";

    [PeerAccessibleDyn]
    public string DependencyStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string CompatibilityStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyStatus { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetySummary { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyProblemLocation { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyProblemUsage { get; set; } = "";

    [PeerAccessibleDyn]
    public string SafetyProblemMessage { get; set; } = "";

    [PeerAccessibleDyn]
    public int SourceLength { get; set; }

    [PeerAccessibleDyn]
    public string BlockedReason { get; set; } = "";

    [PeerAccessibleDyn]
    public string StoredSummary { get; set; } = "";

    [PeerAccessibleDyn]
    public DynMember Member { get; set; }
}
