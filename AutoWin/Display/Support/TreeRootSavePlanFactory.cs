using AutoWin.DynType;
using System.Collections.Generic;
using System.Linq;

namespace AutoWin.Display;

public static class TreeRootSavePlanFactory
{
    public const string NodeNumFieldName = "Index";
    public const string RootNameFieldName = "Root Name";
    public const string DataFieldName = "Host";
    public const string FilenameFieldName = "File Name";

    public static List<DynMemberProvider> Create(IEnumerable<DynHost> rootHosts)
    {
        List<DynMemberProvider> rows = new();
        int nodeNum = 0;
        foreach (DynHost host in rootHosts)
        {
            DynMemberProvider provider = new();
            provider.Fields.Add(NodeNumFieldName, nodeNum);
            provider.Fields.Add(RootNameFieldName, GetRootName(host, nodeNum));
            provider.Fields.Add(DataFieldName, host);
            provider.Fields.Add(FilenameFieldName, GetSerializationFilename(host));
            provider.ToStringFunc = p => "Save filename dialog";
            rows.Add(provider);
            nodeNum++;
        }
        return rows;
    }

    private static object GetSerializationFilename(DynHost host)
    {
        return SerializedRootHostFactory.GetSerializationFilename(host);
    }

    private static string GetRootName(DynHost host, int nodeNum)
    {
        if (!string.IsNullOrWhiteSpace(host.DefDp?.Name))
        {
            return host.DefDp.Name;
        }

        if (host.Data is not null)
        {
            return host.Data.GetType().Name;
        }

        return "Root_" + nodeNum;
    }
}
