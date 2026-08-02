using System;
using System.Collections;
using System.Collections.Generic;
using System.Windows;
using AutoWin.Display;
using AutoWin.Display.Support.Demos;
using AutoWin.DynType;
using AutoWin.ReflectionScript;

namespace AutoWin;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void bttnStartTreeDisplayer_Click(object sender, RoutedEventArgs e)
    {
        var win1 = new WinTreeDisplayer();
        win1.MainDisplayer.Nodes.AddRootHost(ObjectRootHostFactory.Create(new ObjectRootSpec(new DynAttributeDemoWorkspace(), "DynAttribute Demo")));
        win1.MainDisplayer.Nodes.AddRootHost(ObjectRootHostFactory.Create(ObjectRootSpec.ForStatic(typeof(DynAttributeDemoWorkspace), "DynAttribute Demo Type")));
        win1.MainDisplayer.Nodes.AddRootHost(CreateDynHostExtensionMemberDemoHost());
        win1.Show();
    }

    private static DynHost CreateDynHostExtensionMemberDemoHost()
    {
        DynHost host = ObjectRootHostFactory.Create(new ObjectRootSpec(
            new DynHostExtensionMemberDemoData(),
            "DynHost ExtensionMembers Demo"));

        host.AddExtensionMember(
            DynHost.CurrentHostExtensionPath,
            new AttachedValueDynProperty("ProjectedExtensionNote", "This value is stored in ExtensionMembers and projected into AttachedProperties."));

        host.AddExtensionMember(
            DynHost.CurrentHostExtensionPath,
            new AttachedValueDynProperty("ProjectedExtensionNumber", 42));

        host.AddExtensionMember(
            "Child",
            new AttachedValueDynProperty("ProjectedChildExtension", "Stored as Child.ProjectedChildExtension and projected when the Child host is displayed."));

        return host;
    }

    private void bttnStartListDisplayer_Click(object sender, RoutedEventArgs e)
    {
        List<DemoPerson> persons = DemoPersonSamples.CreatePeople();
        var win1 = new WinListDisplayer(persons, "what is your choice?", "list of demo people", "Demo People", new string[] { "customized 1", "customized 2" });
        win1.Show();
    }

    private void bttnStartDictDisplayer_Click(object sender, RoutedEventArgs e)
    {
        Dictionary<string, DemoPerson> persons = DemoPersonSamples.CreatePeopleByKey();
        var win1 = new WinDictDisplayer((IDictionary)persons, "what is your choice?", "Dict of demo people", "Demo People", new string[] { "customized 1", "customized 2" });
        win1.Show();
    }

    private void bttnStartScriptEditor_Click(object sender, RoutedEventArgs e)
    {
        DynHost host = CreateReflectionScriptDemoHost();
        OpenReflectionScriptDemo(host, "ReflectionScript Demo Host", "return this.FirstName");
    }

    private void bttnStartForeignScriptEditor_Click(object sender, RoutedEventArgs e)
    {
        DynHost host = CreateForeignReflectionScriptDemoHost();
        OpenReflectionScriptDemo(host, "Foreign ReflectionScript Demo Host", "return this.FirstName");
    }

    private void bttnStartHostMethodShortcuts_Click(object sender, RoutedEventArgs e)
    {
        AW.RunHosts(CreateHostMethodShortcutDemoHosts(), "Host method shortcut demo");
    }

    private static List<DynHost> CreateHostMethodShortcutDemoHosts()
    {
        DynHost shortcutHost = ObjectRootHostFactory.Create(new ObjectRootSpec(
            new HostMethodShortcutDemo { Name = "Shortcut pad" },
            "Shortcut Pad"));
        DynHost orderHost = ObjectRootHostFactory.Create(new ObjectRootSpec(
            new DynAttributeDemoOrder { OrderId = "SHORTCUT-1001", CustomerName = "Ada" },
            "Demo Order"));
        DynHost workspaceHost = ObjectRootHostFactory.Create(new ObjectRootSpec(
            new DynAttributeDemoWorkspace(),
            "Demo Workspace"));
        DynHost extensionMemberHost = CreateHostMethodShortcutExtensionMemberDemoHost();

        return [shortcutHost, extensionMemberHost, orderHost, workspaceHost];
    }

    private static DynHost CreateHostMethodShortcutExtensionMemberDemoHost()
    {
        DynHost host = ObjectRootHostFactory.Create(new ObjectRootSpec(
            new HostMethodShortcutDemo { Name = "Extension method host" },
            "EM Method Host"));

        host.AddExtensionMember("", new ReflectionScriptDynMethod(
            "VisibleExtensionAction",
            typeof(HostMethodShortcutDemo),
            typeof(string),
            [],
            "this.RunCount = this.RunCount + 1\nthis.LastRun = \"Visible EM run #\" + this.RunCount\nreturn this.LastRun"));
        host.AddExtensionMember("", new ReflectionScriptDynMethod(
            "HiddenExtensionAction",
            typeof(HostMethodShortcutDemo),
            typeof(string),
            [],
            "return \"This should not appear in shortcuts\"",
            [new DisplayMemberDynAttribute { NotDisplayed = true }]));
        host.AddExtensionMember("", new ReflectionScriptDynMethod(
            "ParameterizedExtensionAction",
            typeof(HostMethodShortcutDemo),
            typeof(string),
            [("value", typeof(string))],
            "return value"));

        return host;
    }

    private void OpenReflectionScriptDemo(DynHost host, string title, string script)
    {
        var treeWindow = new WinTreeDisplayer
        {
            Owner = this,
            Title = title
        };
        NodeDisplayer rootNode = treeWindow.MainDisplayer.Nodes.AddRootHost(host);
        treeWindow.Show();

        var win1 = new WinReflectionScriptEditor(host)
        {
            Owner = treeWindow,
            Script = script
        };
        win1.SavedExtensionMember += (_, _) => rootNode.Display();
        win1.Show();
    }

    private static DynHost CreateReflectionScriptDemoHost()
    {
        DemoPerson person = DemoPersonSamples.CreatePeople()[0];
        DynHost host = ObjectRootHostFactory.Create(new ObjectRootSpec(person, "ReflectionScript Demo Person"));

        ReflectionScriptExtensionMemberFactory.AddProperty(
            host,
            DynHost.CurrentHostExtensionPath,
            "ScriptDisplayName",
            typeof(string),
            "return this.FullName + \" from \" + this.City",
            new ReflectionScriptExtensionMemberOptions
            {
                Summary = "Builds a display name from the DemoPerson data.",
                Usage = "Read as host.ScriptDisplayName or this host's extension property.",
                Notes = "Demo EM for testing ReflectionScript SaveTo, SaveAs, and tree projection.",
                AdditionalAttributes =
                [
                    new DisplayMemberDynAttribute
                    {
                        DisplayName = "Script Display Name",
                        DisplayOrder = -20,
                        Tooltip = "ReflectionScript EM projected into the DemoPerson host."
                    }
                ]
            });

        ReflectionScriptExtensionMemberFactory.AddMethod(
            host,
            DynHost.CurrentHostExtensionPath,
            "ScriptGreeting",
            typeof(string),
            [("prefix", typeof(string))],
            "return prefix + \", \" + this.FullName",
            new ReflectionScriptExtensionMemberOptions
            {
                Summary = "Creates a greeting using one method parameter and the current DemoPerson.",
                Usage = "ScriptGreeting(\"Hello\")",
                Notes = "Demo EM method with a parameter for testing metadata, test values, and invocation."
            });

        ReflectionScriptExtensionMemberFactory.AddMethod(
            host,
            DynHost.CurrentHostExtensionPath,
            "ScriptIntroduce",
            typeof(string),
            [],
            "return this.Introduce()",
            new ReflectionScriptExtensionMemberOptions
            {
                Summary = "Returns the DemoPerson introduction through a parameterless ReflectionScript method.",
                Usage = "ScriptIntroduce()",
                Notes = "Demo EM method without parameters for testing method metadata and invocation."
            });

        ReflectionScriptExtensionMemberFactory.AddMethod(
            host,
            DynHost.CurrentHostExtensionPath,
            "BuildConversionCoverage",
            typeof(string),
            [("prefix", typeof(string))],
            """
            total = 0
            for i = 0; i < this.Age; i = i + 1 {
                if i > 5 {
                    break
                }

                if i == 2 {
                    continue
                }

                total = total + i
            }

            tags = new {List<string>}()
            tags.Add(prefix)
            tags.Add(this.FirstName)

            joined = ""
            foreach item in ["A", "B", "C"] {
                joined = joined + item
            }

            while total < 20 {
                total = total + 3
            }

            this.City = this.City + ""
            name = host.ScriptDisplayName
            adult = this.Age >= 18 and not (this.FirstName == "")

            if adult {
                return prefix + ":" + name + ":" + joined + ":" + cast({string}, total)
            } else {
                throw "person is not adult"
            }
            """,
            new ReflectionScriptExtensionMemberOptions
            {
                Summary = "Exercises the native C# conversion coverage subset for DemoPerson.",
                Usage = "BuildConversionCoverage(\"Demo\")",
                Notes = "Includes loops, break/continue, constructor calls, foreach, while, assignment, host EM access, boolean operators, cast, return, and throw.",
                Dependencies = ["ScriptDisplayName"],
                ArgDefaultValues = ["Demo"]
            });

        ReflectionScriptExtensionMemberFactory.AddStoredProperty(
            host,
            DynHost.CurrentHostExtensionPath,
            "ScriptNote",
            typeof(string),
            "initial stored note",
            new ReflectionScriptExtensionMemberOptions
            {
                Summary = "Writable stored ReflectionScript property for testing EM value storage.",
                Usage = "host.ScriptNote = \"updated\" or host.em.SetValue(\"ScriptNote\", \"updated\")",
                Notes = "Demo stored EM for testing host.ScriptNote, host.em.GetValue, host.em.SetValue, and stored-value metadata.",
                AdditionalAttributes =
                [
                    new DisplayMemberDynAttribute
                    {
                        DisplayName = "Script Note",
                        DisplayOrder = -19,
                        Tooltip = "Stored ReflectionScript EM value projected into the DemoPerson host."
                    }
                ]
            });

        return host;
    }

    private static DynHost CreateForeignReflectionScriptDemoHost()
    {
        DemoPerson person = DemoPersonSamples.CreatePeople()[0];
        DynHost host = ObjectRootHostFactory.Create(new ObjectRootSpec(person, "Foreign ReflectionScript Demo Person"));

        AttachedValueDynProperty publicNote = new("PublicForeignNote", "Approved peer-accessible extension note.", typeof(string))
        {
            Attributes = [new PeerAccessibleDynAttribute()]
        };
        host.AddExtensionMember(DynHost.CurrentHostExtensionPath, publicNote);
        host.AddExtensionMember(
            DynHost.CurrentHostExtensionPath,
            new AttachedValueDynProperty("PrivateForeignNote", "This extension member should be denied.", typeof(string)));

        ReflectionScriptAccessPolicyBuilder.ForForeignHost(host)
            .ApproveDynMember(nameof(DemoPerson.FirstName), ReflectionScriptAccessCapability.Read)
            .ApproveDynMember(nameof(DemoPerson.FullName), ReflectionScriptAccessCapability.Read)
            .ApproveDynMember(nameof(DemoPerson.Introduce), ReflectionScriptAccessCapability.Execute)
            .ApproveDynMember(nameof(DemoPerson.PublicGreeting), ReflectionScriptAccessCapability.Execute)
            .ApproveDynMember(nameof(DemoPerson.FormatGreeting), ReflectionScriptAccessCapability.Execute)
            .ApproveDynMember(nameof(DemoPerson.FormatGreetingByTone), ReflectionScriptAccessCapability.Execute)
            .ApprovePeerAccessibleExtensionMembers()
            .AttachToHost();

        return host;
    }

    private void bttnStartLogWindow_Click(object sender, RoutedEventArgs e)
    {
        WinLogViewer win1 = new();
        win1.Show();
    }

    private void bttnOpenExperiments_Click(object sender, RoutedEventArgs e)
    {
        ExperimentingFeaturesWindow win1 = new();
        win1.Owner = this;
        win1.Show();
    }

    [Serializable]
    private class DynHostExtensionMemberDemoData
    {
        public string RegularProperty { get; set; } = "Regular reflected property from the demo data object.";
        public DynHostExtensionMemberDemoChild Child { get; set; } = new();
        public string WhatToLookFor { get; set; } = "This is separate from the DynAttribute tour. Expand this root to see current-host ExtensionMembers projected as attached properties, then expand Child to see a child-path ExtensionMember.";
    }

    [Serializable]
    private class DynHostExtensionMemberDemoChild
    {
        public string RegularChildProperty { get; set; } = "Child exists so the root can store and project Child.ProjectedChildExtension.";
    }
}
