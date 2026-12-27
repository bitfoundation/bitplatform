using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace Bit.BlazorUI.Tests;

/// <summary>
/// Reads the IL of the packages, for the contract tests that check what a method calls or reads.
/// </summary>
internal static class IlReader
{
    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
                                                                                     .Select(f => (OpCode)f.GetValue(null)!)
                                                                                     .ToDictionary(o => o.Value);

    /// <summary>The instructions of a method, each with its metadata token when it takes one.</summary>
    public static IEnumerable<(OpCode OpCode, int Token)> Instructions(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        var offset = 0;

        while (offset < il.Length)
        {
            short value = il[offset++];
            if (value == 0xFE) value = unchecked((short)(0xFE00 | il[offset++]));

            var opCode = OpCodesByValue[value];
            var token = 0;

            switch (opCode.OperandType)
            {
                case OperandType.InlineNone:
                    break;
                case OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar:
                    offset += 1;
                    break;
                case OperandType.InlineVar:
                    offset += 2;
                    break;
                case OperandType.InlineI8 or OperandType.InlineR:
                    offset += 8;
                    break;
                case OperandType.InlineSwitch:
                    offset += 4 + BitConverter.ToInt32(il, offset) * 4;
                    break;
                default:
                    token = BitConverter.ToInt32(il, offset);
                    offset += 4;
                    break;
            }

            yield return (opCode, token);
        }
    }

    /// <summary>The member a token of the method's IL stands for, or null for a token that is none.</summary>
    public static MemberInfo? Resolve(MethodBase method, int token)
    {
        try
        {
            var typeArguments = method.DeclaringType is { IsGenericType: true } declaringType ? declaringType.GetGenericArguments() : null;
            var methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;

            return method.Module.ResolveMember(token, typeArguments, methodArguments);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
