namespace WinAutomator;

using System.IO;
using System.Text.Json;
using AutoWin.DynType;
using WinAutomator.Demo;

public static class AutomatorRegistryStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string RegistryFilePath =>
        Path.Combine(AppSettingsStore.SettingsDirectory, "automators.json");

    public static AutomatorRegistry Load()
    {
        if (!File.Exists(RegistryFilePath))
        {
            AutomatorRegistry defaults = CreateDefaults();
            Save(defaults);
            return defaults;
        }

        try
        {
            RegistryDocument? document = JsonSerializer.Deserialize<RegistryDocument>(
                File.ReadAllText(RegistryFilePath),
                JsonOptions);
            AutomatorRegistry registry = new();
            foreach (AutomatorRecord record in document?.Automators ?? [])
            {
                if (string.IsNullOrWhiteSpace(record.HostBase64))
                {
                    continue;
                }

                if (AutoWin.SerializeExt.DecodeDataBase64(record.HostBase64) is not DynHost host
                    || host.Data is not Automator automator)
                {
                    continue;
                }

                automator.AttachHost(host);
                registry.Add(automator);
            }

            if (registry.Automators.Count == 0)
            {
                return CreateDefaults();
            }

            registry.AttachAll();
            return registry;
        }
        catch
        {
            return CreateDefaults();
        }
    }

    public static void Save(AutomatorRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.NormalizeAutomatorNames();
        Directory.CreateDirectory(AppSettingsStore.SettingsDirectory);
        RegistryDocument document = new();
        foreach (Automator automator in registry.Automators)
        {
            DynHost host = automator.Host;
            object? variables = null;
            bool hadVariables = host.Attachments.TryGetValue(
                AutomatorRegistry.ContextVariablesAttachmentKey,
                out variables);
            object? globalFunctions = null;
            bool hadGlobalFunctions = host.Attachments.TryGetValue(
                AutomatorRegistry.ContextGlobalFunctionsAttachmentKey,
                out globalFunctions);
            if (hadVariables)
            {
                host.Attachments.Remove(AutomatorRegistry.ContextVariablesAttachmentKey);
            }
            if (hadGlobalFunctions)
            {
                host.Attachments.Remove(AutomatorRegistry.ContextGlobalFunctionsAttachmentKey);
            }

            try
            {
                document.Automators.Add(new AutomatorRecord
                {
                    HostBase64 = AutoWin.SerializeExt.EncodeDataBase64(host)
                });
            }
            finally
            {
                if (hadVariables)
                {
                    host.Attachments[AutomatorRegistry.ContextVariablesAttachmentKey] = variables!;
                }
                if (hadGlobalFunctions)
                {
                    host.Attachments[AutomatorRegistry.ContextGlobalFunctionsAttachmentKey] = globalFunctions!;
                }
            }
        }

        File.WriteAllText(RegistryFilePath, JsonSerializer.Serialize(document, JsonOptions));
    }

    private static AutomatorRegistry CreateDefaults()
    {
        AutomatorRegistry registry = new();
        _ = InvoiceDemoAutomatorInstaller.EnsureInstalled(registry);
        registry.Add("Office");
        registry.Add("Browser");
        registry.Add("File Explorer");
        return registry;
    }

    private sealed class RegistryDocument
    {
        public List<AutomatorRecord> Automators { get; set; } = [];
    }

    private sealed class AutomatorRecord
    {
        public string HostBase64 { get; set; } = "";
    }
}
