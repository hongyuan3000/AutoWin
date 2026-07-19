namespace AutoWin.ReflectionScript;

public readonly record struct ReflectionScriptReceptorOfferSnapshot(
    ReflectionScriptExtensionMemberOfferStatus Status,
    int MemberCount,
    string Note,
    string MemberKeys);
