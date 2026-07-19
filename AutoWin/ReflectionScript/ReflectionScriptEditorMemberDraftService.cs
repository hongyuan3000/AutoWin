using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AutoWin.DynType;

namespace AutoWin.ReflectionScript;

public sealed class ReflectionScriptEditorMemberDraftService
{
    public ReflectionScriptMemberMetadataEditModel CreateSaveAsMetadataModel(
        DynHost host,
        string currentExtensionMemberKey,
        ReflectionScriptExtensionMemberEditorService editorService,
        out string saveHostPath)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(editorService);

        saveHostPath = DynHost.CurrentHostExtensionPath;
        if (!string.IsNullOrWhiteSpace(currentExtensionMemberKey)
            && editorService.TryLoad(
                host,
                currentExtensionMemberKey,
                out ReflectionScriptEditableMember currentMember,
                out _))
        {
            saveHostPath = DynHost.GetExtensionMemberHostPath(currentExtensionMemberKey);
            return editorService.CreateMetadataCopyModel(host, currentMember);
        }

        ReflectionScriptMemberMetadataEditModel model = editorService.CreateMetadataModel(host);
        model.Name = "Script";
        model.Kind = ReflectionScriptEditableMemberKind.Property;
        model.ReturnTypeName = "object";
        model.Summary = "Script-backed extension member created from the ReflectionScript editor.";
        return model;
    }

    public string CreateTestAssignments(ReflectionScriptEditableMember member)
        => EnsureTestAssignments(member, "");

    public string EnsureTestAssignments(
        ReflectionScriptEditableMember member,
        string existingAssignments)
    {
        if (member.Kind != ReflectionScriptEditableMemberKind.Method)
        {
            return existingAssignments ?? "";
        }

        (string ParamName, Type ParamType)[] parameters = member.Parameters ?? [];
        string existing = existingAssignments ?? "";
        string sourceWithoutComments = ReflectionScriptScriptAnalyzer.StripLineComments(existing);
        StringBuilder result = new(existing);
        for (int index = 0; index < parameters.Length; index++)
        {
            (string ParamName, Type ParamType) parameter = parameters[index];
            if (string.IsNullOrWhiteSpace(parameter.ParamName)
                || ContainsAssignment(sourceWithoutComments, parameter.ParamName))
            {
                continue;
            }

            AppendLineBeforeAssignment(result);
            result.Append(CreateTestAssignment(member, parameters.Length, parameter, index));
            sourceWithoutComments += Environment.NewLine + parameter.ParamName + " = null";
        }
        return result.ToString();
    }

    private static bool ContainsAssignment(string source, string parameterName)
        => Regex.IsMatch(
            source ?? "",
            @"(?:^|[;\r\n])\s*" + Regex.Escape(parameterName) + @"\s*=(?!=)",
            RegexOptions.CultureInvariant);

    private static void AppendLineBeforeAssignment(StringBuilder text)
    {
        if (text.Length == 0 || text[^1] is '\r' or '\n')
        {
            return;
        }
        text.AppendLine();
    }

    private static string CreateTestAssignment(
        ReflectionScriptEditableMember member,
        int parameterCount,
        (string ParamName, Type ParamType) parameter,
        int index)
    {
        string valueLiteral = ReflectionScriptDynMemberFormatter.TryGetDefaultValue(parameterCount, member.ArgDefaultValues, index, out object defaultValue)
            ? CreateValueLiteral(defaultValue, parameter.ParamType)
            : CreateDefaultValueLiteral(parameter.ParamType);
        return parameter.ParamName + " = " + valueLiteral;
    }

    private static string CreateDefaultValueLiteral(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string) || type == typeof(char))
        {
            return "\"\"";
        }

        if (type == typeof(bool))
        {
            return "false";
        }

        if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
        {
            return "0.0";
        }

        if (type is not null && type.IsPrimitive)
        {
            return "0";
        }

        return "null";
    }

    private static string CreateValueLiteral(object value, Type type)
    {
        if (value is null)
        {
            return "null";
        }

        Type targetType = Nullable.GetUnderlyingType(type) ?? type ?? value.GetType();
        if (targetType == typeof(string))
        {
            return "\"" + Convert.ToString(value, CultureInfo.InvariantCulture).Replace("\"", "\"\"") + "\"";
        }

        if (targetType == typeof(char))
        {
            return "\"" + Convert.ToString(value, CultureInfo.InvariantCulture).Replace("\"", "\"\"") + "\"";
        }

        if (targetType == typeof(bool))
        {
            return Equals(value, true) ? "true" : "false";
        }

        if (targetType.IsEnum)
        {
            return "{" + targetType.FullName + "}." + value;
        }

        if (value is IFormattable formattable)
        {
            return formattable.ToString(null, CultureInfo.InvariantCulture);
        }

        return "null";
    }
}
