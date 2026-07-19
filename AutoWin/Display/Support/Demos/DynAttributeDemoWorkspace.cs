using System;
using System.Collections.Generic;
using System.Linq;
using AutoWin.DynType;

namespace AutoWin.Display.Support.Demos;

[Serializable]
[DisplayTypeDyn(OriginalOrder = true)]
public class DynAttributeDemoWorkspace
{
    [DisplayMemberDyn(DisplayName = "Static Demo Tip", DisplayOrder = -20, Tooltip = "Shown on the static type root.")]
    public static string StaticDemoTip =>
        "This static root shows static properties and actions without creating a workspace instance.";

    [DisplayMemberDyn(DisplayName = "Try This First", DisplayOrder = -10, Tooltip = "Short walkthrough for the built-in DynAttribute demo.")]
    public string Instructions =>
        "1. Expand Current Order. 2. Try its Customer, Quantity, Unit Price, Status, Approve, and Format Summary actions. 3. Run Create Order Result, then Consume Order. 4. Inspect Demo Map, Demo People, and Root Spec Examples.";

    [DisplayMemberDyn(DisplayName = "Attribute Examples", DisplayOrder = -5, Tooltip = "Where to find the main DynAttribute examples in this workspace.")]
    public List<DynAttributeDemoExample> AttributeExamples { get; } =
    [
        new() { Attribute = "DisplayMemberDyn", WhereToLook = "Current Order and top-level workspace members", WhatItShows = "Ordered display names, tooltips, and hidden scratch values." },
        new() { Attribute = "DisplayTypeDyn", WhereToLook = "Current Order and this workspace", WhatItShows = "Current Order hides CustomerChoices, and the workspace keeps deliberate member order." },
        new() { Attribute = "InlineActionDyn", WhereToLook = "Create Order Result, Summarize People, Create Root Hosts", WhatItShows = "Methods can appear as direct toolbar actions." },
        new() { Attribute = "MemberActionDyn", WhereToLook = "Current Order: Customer, Status, Quantity, Unit Price", WhatItShows = "List choices, method-sourced choices, run actions, and auto-set actions." },
        new() { Attribute = "ParamSourceDyn", WhereToLook = "Consume Order and Summarize People MethodRunner arguments", WhatItShows = "Arguments can be filled from current object members or result history." },
        new() { Attribute = "InvocationHandlerDyn", WhereToLook = "Current Order -> Format Summary", WhatItShows = "Pre/post handlers update the hidden InternalAuditNote around invocation." },
        new() { Attribute = "HostAttachedActionDyn", WhereToLook = "Demo People list/dict views", WhatItShows = "Collection views add Refresh, Filter, and Settings actions." },
        new() { Attribute = "ObjectRootSpec", WhereToLook = "Root Spec Examples", WhatItShows = "Object, static type, and empty typed roots with local display settings." },
        new() { Attribute = "ResultHistory", WhereToLook = "Create Order Result and Create People Result", WhatItShows = "Returned objects can feed later MethodRunner arguments." },
    ];

    [DisplayMemberDyn(DisplayName = "Current Order", DisplayOrder = 0, Tooltip = "Best first object to expand. It demonstrates ordered members and member-level actions.")]
    public DynAttributeDemoOrder CurrentOrder { get; set; } = new();

    [DisplayMemberDyn(DisplayName = "Last Action", DisplayOrder = 1, Tooltip = "Updated by workspace actions so the demo has visible state changes.")]
    public string LastAction { get; set; } = "No workspace action has run.";

    [DisplayMemberDyn(DisplayName = "Sample Orders", DisplayOrder = 2, Tooltip = "Small order list for list/grid display behavior.")]
    public List<DynAttributeDemoOrder> Orders { get; } =
    [
        new DynAttributeDemoOrder(),
        new DynAttributeDemoOrder { OrderId = "DEMO-1002", CustomerName = "Grace", Quantity = 4, UnitPrice = 7.25m },
        new DynAttributeDemoOrder { OrderId = "DEMO-1003", CustomerName = "Katherine", Quantity = 1, UnitPrice = 19.95m },
    ];

    [DisplayMemberDyn(DisplayName = "Demo People", DisplayOrder = 3, Tooltip = "Base and derived DemoPerson items for list filtering and common-base experiments.")]
    public List<DemoPerson> People { get; } = DemoPersonSamples.CreatePeople();

    [DisplayMemberDyn(DisplayName = "Demo People By Key", DisplayOrder = 4, Tooltip = "Dictionary sample using the same inherited person demo types.")]
    public Dictionary<string, DemoPerson> PeopleByKey { get; } = DemoPersonSamples.CreatePeopleByKey();

    [DisplayMemberDyn(DisplayName = "Root Spec Examples", DisplayOrder = 5, Tooltip = "ObjectRootSpec examples: object root, static type root, and empty typed root with local display settings.")]
    public List<ObjectRootSpec> RootSpecs { get; } =
    [
        new ObjectRootSpec(
            new DynAttributeDemoOrder { OrderId = "ROOT-3001", CustomerName = "Ada" },
            "Order object root"),
        ObjectRootSpec.ForStatic(typeof(DynAttributeDemoOrder), "Order static type root"),
        ObjectRootSpec.ForEmpty(
            typeof(DynAttributeDemoOrder),
            "Empty order root",
            new DisplaySettings
            {
                AutoExpandLevel = 1,
                List_ShowItemDetails = false
            }),
    ];

    [DisplayMemberDyn(NotDisplayed = true)]
    public string ScratchState = "Hidden workspace scratch value.";

    [InlineActionDyn(DisplayName = "Create Static Order", ToolTip = "Static action available from the DynAttribute Demo Type root.")]
    public static DynAttributeDemoOrder CreateStaticOrder()
    {
        return new DynAttributeDemoOrder
        {
            OrderId = "STATIC-4001",
            CustomerName = "Static",
            Quantity = 1,
            UnitPrice = 42m,
            Status = "Created from static type root",
        };
    }

    [InlineActionDyn(DisplayName = "Create Workspace", ToolTip = "Create a new DynAttribute demo workspace from the static type root.")]
    public static DynAttributeDemoWorkspace CreateWorkspace()
    {
        return new DynAttributeDemoWorkspace
        {
            LastAction = "Workspace created from static type root.",
        };
    }

    [InlineActionDyn(DisplayName = "Create Order Result", ToolTip = "Return an order so it is added to result history.")]
    public DynAttributeDemoOrder CreateDemoResult()
    {
        this.LastAction = "Created demo result RESULT-2001.";
        return new DynAttributeDemoOrder
        {
            OrderId = "RESULT-2001",
            CustomerName = "Linus",
            Quantity = 3,
            UnitPrice = 5.50m,
            Status = "Produced",
        };
    }

    [InlineActionDyn(DisplayName = "Consume Order", ToolTip = "Use MethodRunner's Use Result action for the order argument.")]
    public string ConsumeOrder(
        [ParamSourceDyn(SourcePath = nameof(CurrentOrder), ActionName = "Use Current Order", Hint = "Consume Order can use CurrentOrder directly or Use Result after Create Demo Result.")]
        DynAttributeDemoOrder order)
    {
        this.LastAction = "Consumed order " + (order?.OrderId ?? "<null>") + ".";
        return "Consumed " + order?.Summary;
    }

    [InlineActionDyn(DisplayName = "Summarize People", ToolTip = "Shows ParamSourceDyn with a list containing inherited item types.")]
    public string SummarizePeople(
        [ParamSourceDyn(SourcePath = nameof(People), ActionName = "Use Demo People", Hint = "Use Demo People to pass the built-in list with DemoPerson, DemoPainter, and DemoWorker items.")]
        List<DemoPerson> people)
    {
        people ??= new List<DemoPerson>();
        List<Type> itemTypes = people
            .Where(person => person is not null)
            .Select(person => person.GetType())
            .ToList();
        string typeNames = string.Join(", ", itemTypes
            .Select(type => type.Name)
            .Distinct()
            .OrderBy(name => name));
        Type commonBase = GetCommonBaseType(itemTypes);
        this.LastAction = "Summarized " + people.Count + " people.";
        return $"People:{people.Count}; Types:{typeNames}; CommonBase:{commonBase.Name}";
    }

    public string TestTwoArgs(
        [ParamSourceDyn(SourcePath = nameof(CurrentOrder), ActionName = "Use Current Order", Hint = "First arg can use the current demo order.")]
        DynAttributeDemoOrder order,
        string note = "review")
    {
        string orderId = order?.OrderId ?? "<null>";
        this.LastAction = "Tested two args for " + orderId + ".";
        return $"TwoArgs Order:{orderId}; Note:{note}";
    }

    public string TestThreeArgs(
        [ParamSourceDyn(SourcePath = nameof(CurrentOrder), ActionName = "Use Current Order", Hint = "First arg can use the current demo order.")]
        DynAttributeDemoOrder order,
        int repeatCount = 2,
        string suffix = "ok")
    {
        string orderId = order?.OrderId ?? "<null>";
        this.LastAction = "Tested three args for " + orderId + ".";
        return string.Join(" | ", Enumerable.Repeat($"{orderId}:{suffix}", Math.Max(0, repeatCount)));
    }

    [InlineActionDyn(DisplayName = "Create People Result", ToolTip = "Return a mixed DemoPerson list so Summarize People can consume it from result history.")]
    public List<DemoPerson> CreatePeopleResult()
    {
        List<DemoPerson> result = this.People
            .Where(person => person is DemoPainter or DemoWorker)
            .ToList();
        this.LastAction = "Created people result with " + result.Count + " items.";
        return result;
    }

    [InlineActionDyn(DisplayName = "Create Root Hosts", ToolTip = "Convert Root Spec Examples into DynHost roots.")]
    public List<DynHost> CreateRootHosts()
    {
        this.LastAction = "Created " + this.RootSpecs.Count + " root hosts.";
        return this.RootSpecs.ConvertAll(ObjectRootHostFactory.Create);
    }

    [InlineActionDyn(DisplayName = "Reset Demo", ToolTip = "Reset the current order and workspace status.")]
    public void ResetDemo()
    {
        this.CurrentOrder.ResetOrder();
        this.LastAction = "Demo reset.";
    }

    private static Type GetCommonBaseType(List<Type> itemTypes)
    {
        if (itemTypes.Count == 0)
        {
            return typeof(object);
        }

        Type candidate = itemTypes[0];
        while (candidate is not null && itemTypes.Any(type => !candidate.IsAssignableFrom(type)))
        {
            candidate = candidate.BaseType;
        }

        return candidate ?? typeof(object);
    }
}
