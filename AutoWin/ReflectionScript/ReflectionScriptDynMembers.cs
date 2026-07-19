using System;
using System.Runtime.Serialization;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

[Serializable]
public sealed class ReflectionScriptDynProperty : DynProperty
{
    [NonSerialized]
    private object runtimeValue;

    private object serializedValue;

    public ReflectionScriptDynProperty(
        string name,
        Type objectType,
        Type returnType,
        string source,
        DynAttribute[] attributes = null)
        : base(DynClass.GetClass(objectType ?? typeof(object)), returnType ?? typeof(object), null)
    {
        this.Name = name;
        this.Source = source ?? "";
        this.Attributes = attributes ?? [];
        this.canWrite = ReflectionScriptPropertyAccessorParser.TryParseAccessorSource(
            this.Source,
            out ReflectionScriptPropertyAccessors accessors,
            out _)
            && accessors.HasSetter;
    }

    public override string Name { get; }

    public string Source { get; }

    public bool IsStored { get; private init; }

    public object Value
    {
        get => this.runtimeValue;
        private set => this.SetStoredValue(value);
    }

    public bool IsStoredValueSerializable { get; private set; } = true;

    public bool WasStoredValueSkippedOnSerialization { get; private set; }

    public static ReflectionScriptDynProperty CreateStored(
        string name,
        Type objectType,
        Type returnType,
        object value,
        DynAttribute[] attributes = null)
    {
        Type actualReturnType = returnType ?? typeof(object);
        ReflectionScriptDynProperty property = new(
            name,
            objectType ?? typeof(object),
            actualReturnType,
            "",
            attributes)
        {
            IsStored = true,
            canWrite = true
        };
        property.SetStoredValue(value);
        return property;
    }

    public override object GetValue(DynHost host, params object[] args)
    {
        if (this.IsStored)
        {
            return this.Value;
        }

        ReflectionScriptResult dependencyResult = ReflectionScriptDependencyValidator.Default.ValidateMember(host, this);
        if (!dependencyResult.Success)
        {
            throw new InvalidOperationException(dependencyResult.ErrorMessage);
        }

        if (TryGetAccessors(out ReflectionScriptPropertyAccessors accessors, out string errorMessage))
        {
            if (!accessors.HasGetter)
            {
                throw new InvalidOperationException("ReflectionScript property getter is not defined: " + this.Name);
            }

            return ExecuteAccessor(host, accessors.CreateGetterSource(), args).ReturnValue;
        }

        if (errorMessage is not null)
        {
            throw new InvalidOperationException(errorMessage);
        }

        ReflectionScriptResult result = ReflectionScriptRuntime.Execute(
            ReflectionScriptExecutionRequestFactory.Create(
                host,
                this.Source,
                this.Name,
                args,
                GetExecutionBudget(this.Attributes)));

        if (!result.Success)
        {
            throw new InvalidOperationException(result.DisplayErrorMessage);
        }

        return result.ReturnValue;
    }

    public override void SetValue(DynHost host, object value, params object[] args)
    {
        if (this.IsStored)
        {
            this.SetStoredValue(value);
            return;
        }

        ReflectionScriptResult dependencyResult = ReflectionScriptDependencyValidator.Default.ValidateMember(host, this);
        if (!dependencyResult.Success)
        {
            throw new InvalidOperationException(dependencyResult.ErrorMessage);
        }

        if (TryGetAccessors(out ReflectionScriptPropertyAccessors accessors, out string errorMessage))
        {
            if (!accessors.HasSetter)
            {
                throw new NotSupportedException("ReflectionScript property setter is not defined: " + this.Name);
            }

            ReflectionScriptResult result = ExecuteSetterAccessor(host, accessors, value);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return;
        }

        if (errorMessage is not null)
        {
            throw new InvalidOperationException(errorMessage);
        }

        throw new NotSupportedException("ReflectionScript properties are read-only unless they are stored or define a set block.");
    }

    public static bool TryValidateStoredValueType(
        string propertyName,
        Type returnType,
        object value,
        out string errorMessage)
    {
        errorMessage = null;
        try
        {
            ValidateStoredValueType(propertyName, returnType, value);
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    [OnSerializing]
    private void OnSerializing(StreamingContext context)
    {
        if (!this.IsStored)
        {
            this.serializedValue = null;
            this.IsStoredValueSerializable = true;
            this.WasStoredValueSkippedOnSerialization = false;
            return;
        }

        if (TryCloneSerializableStoredValue(this.runtimeValue, out object clone))
        {
            this.serializedValue = clone;
            this.IsStoredValueSerializable = true;
            this.WasStoredValueSkippedOnSerialization = false;
            return;
        }

        this.serializedValue = null;
        this.IsStoredValueSerializable = false;
        this.WasStoredValueSkippedOnSerialization = true;
    }

    [OnDeserialized]
    private void OnDeserialized(StreamingContext context)
    {
        this.runtimeValue = this.IsStored ? this.serializedValue : null;
    }

    private static ReflectionScriptExecutionBudget GetExecutionBudget(DynAttribute[] attributes)
    {
        foreach (DynAttribute attribute in attributes ?? [])
        {
            if (attribute is ReflectionScriptExecutionBudgetDynAttribute budget)
            {
                return new ReflectionScriptExecutionBudget
                {
                    MaxRunTime = TimeSpan.FromMilliseconds(budget.MaxRunTimeMilliseconds),
                    MaxInstructionCount = budget.MaxInstructionCount,
                    AllowUserPrompt = budget.AllowUserPrompt,
                    CapsLockSuspension = budget.CapsLockSuspension
                };
            }
        }

        return null;
    }

    private bool TryGetAccessors(out ReflectionScriptPropertyAccessors accessors, out string errorMessage)
    {
        return ReflectionScriptPropertyAccessorParser.TryParseAccessorSource(this.Source, out accessors, out errorMessage);
    }

    private ReflectionScriptResult ExecuteAccessor(
        DynHost host,
        string source,
        object[] args)
    {
        ReflectionScriptResult result = ReflectionScriptRuntime.Execute(
            ReflectionScriptExecutionRequestFactory.Create(
                host,
                source,
                this.Name,
                args,
                GetExecutionBudget(this.Attributes)));

        if (!result.Success)
        {
            throw new InvalidOperationException(result.ErrorMessage);
        }

        return result;
    }

    private ReflectionScriptResult ExecuteSetterAccessor(
        DynHost host,
        ReflectionScriptPropertyAccessors accessors,
        object value)
    {
        ReflectionScriptExecutionRequest request = ReflectionScriptExecutionRequestFactory.Create(
            host,
            accessors.CreateSetterSource(),
            this.Name,
            [],
            GetExecutionBudget(this.Attributes));
        request.Context.Variables[accessors.SetValueName] = value;
        return ReflectionScriptRuntime.Execute(request);
    }

    private void SetStoredValue(object value)
    {
        ValidateStoredValueType(this.Name, this.ReturnType, value);
        this.runtimeValue = value;
        this.serializedValue = null;
        this.IsStoredValueSerializable = TryCloneSerializableStoredValue(value, out _);
        this.WasStoredValueSkippedOnSerialization = false;
    }

    private static void ValidateStoredValueType(string propertyName, Type returnType, object value)
    {
        Type actualReturnType = returnType ?? typeof(object);
        if (value is null)
        {
            if (actualReturnType.IsValueType && Nullable.GetUnderlyingType(actualReturnType) is null)
            {
                throw new InvalidOperationException(
                    "Value for stored ReflectionScript property '"
                    + propertyName
                    + "' cannot be null because the property return type is "
                    + actualReturnType.FullName
                    + ".");
            }

            return;
        }

        if (actualReturnType != typeof(object) && !actualReturnType.IsAssignableFrom(value.GetType()))
        {
            throw new InvalidOperationException(
                "Value for stored ReflectionScript property '"
                + propertyName
                + "' has type "
                + value.GetType().FullName
                + " but the property return type is "
                + actualReturnType.FullName
                + ".");
        }
    }

    private static bool TryCloneSerializableStoredValue(object value, out object clone)
    {
        clone = null;
        if (value is null)
        {
            return true;
        }

        try
        {
            clone = global::AutoWin.SerializeExt.DeepClone(value);
            return true;
        }
        catch (Exception ex) when (ex is SerializationException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }
}

[Serializable]
public sealed class ReflectionScriptDynMethod : DynMethod
{
    public ReflectionScriptDynMethod(
        string name,
        Type objectType,
        Type returnType,
        (string, Type)[] parameters,
        string source,
        DynAttribute[] attributes = null)
        : base(DynClass.GetClass(objectType ?? typeof(object)), returnType ?? typeof(object), parameters ?? [])
    {
        this.Name = name;
        this.Source = source ?? "";
        this.Attributes = attributes ?? [];
    }

    public override string Name { get; }

    public string Source { get; }

    public override object invoke(DynHost host, params object[] args)
    {
        using IDisposable invocationScope = ReflectionScriptInvocationGuard.Enter(host, this.Name);
        using IDisposable interruptionLocationScope = ActionInterruptionService.BeginExecutionLocation(
            host.HostId,
            host.DataType?.FullName ?? host.DefType?.FullName ?? "",
            this.Name);
        ReflectionScriptResult dependencyResult = ReflectionScriptDependencyValidator.Default.ValidateMember(host, this);
        if (!dependencyResult.Success)
        {
            throw new InvalidOperationException(dependencyResult.ErrorMessage);
        }

        object[] effectiveArgs = BuildEffectiveArgs(args ?? []);
        ReflectionScriptExecutionRequest request = ReflectionScriptExecutionRequestFactory.Create(
            host,
            this.Source,
            this.Name,
            effectiveArgs,
            GetExecutionBudget(this.Attributes));
        ReflectionScriptContext context = request.Context;
        context.Variables["args"] = effectiveArgs;
        for (int i = 0; i < this.Params.Length && i < effectiveArgs.Length; i++)
        {
            string parameterName = this.Params[i].ParamName;
            if (!string.IsNullOrWhiteSpace(parameterName))
            {
                context.Variables[parameterName] = effectiveArgs[i];
            }
        }

        ReflectionScriptResult result = ReflectionScriptRuntime.Execute(request);

        if (!result.Success)
        {
            throw new InvalidOperationException(result.ErrorMessage);
        }

        return result.ReturnValue;
    }

    private object[] BuildEffectiveArgs(object[] args)
    {
        (string ParamName, Type ParamType)[] parameters = this.Params ?? [];
        int requiredCount = ReflectionScriptDynMemberFormatter.GetRequiredArgumentCount(this);
        if (args.Length < requiredCount || args.Length > parameters.Length)
        {
            throw new InvalidOperationException(ReflectionScriptDynMemberFormatter.FormatArgumentCountMismatch(
                this.Name,
                requiredCount,
                parameters.Length,
                args.Length));
        }

        object[] effectiveArgs = new object[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            object value = i < args.Length
                ? args[i]
                : ReflectionScriptDynMemberFormatter.TryGetDefaultValue(this, i, out object defaultValue)
                    ? defaultValue
                    : null;
            if (!ReflectionScriptInterpreter.TryCastValue(value, parameters[i].ParamType, out effectiveArgs[i], out string errorMessage))
            {
                throw new InvalidOperationException(errorMessage);
            }
        }

        return effectiveArgs;
    }

    private static ReflectionScriptExecutionBudget GetExecutionBudget(DynAttribute[] attributes)
    {
        foreach (DynAttribute attribute in attributes ?? [])
        {
            if (attribute is ReflectionScriptExecutionBudgetDynAttribute budget)
            {
                return new ReflectionScriptExecutionBudget
                {
                    MaxRunTime = TimeSpan.FromMilliseconds(budget.MaxRunTimeMilliseconds),
                    MaxInstructionCount = budget.MaxInstructionCount,
                    AllowUserPrompt = budget.AllowUserPrompt,
                    CapsLockSuspension = budget.CapsLockSuspension
                };
            }
        }

        return null;
    }
}
