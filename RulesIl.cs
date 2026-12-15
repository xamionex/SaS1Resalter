using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace SaS1Resalter
{
    /// <summary>Small IL helpers shared by the rules transpilers.</summary>
    internal static class RulesIl
    {
        public static bool IsLocalLoad(CodeInstruction instruction)
        {
            var op = instruction.opcode;
            return op == OpCodes.Ldloc
                || op == OpCodes.Ldloc_S
                || op == OpCodes.Ldloc_0
                || op == OpCodes.Ldloc_1
                || op == OpCodes.Ldloc_2
                || op == OpCodes.Ldloc_3;
        }

        public static bool IsLocalStore(CodeInstruction instruction)
        {
            var op = instruction.opcode;
            return op == OpCodes.Stloc
                || op == OpCodes.Stloc_S
                || op == OpCodes.Stloc_0
                || op == OpCodes.Stloc_1
                || op == OpCodes.Stloc_2
                || op == OpCodes.Stloc_3;
        }

        public static int LocalIndex(CodeInstruction instruction)
        {
            var op = instruction.opcode;
            if (op == OpCodes.Ldloc_0 || op == OpCodes.Stloc_0) return 0;
            if (op == OpCodes.Ldloc_1 || op == OpCodes.Stloc_1) return 1;
            if (op == OpCodes.Ldloc_2 || op == OpCodes.Stloc_2) return 2;
            if (op == OpCodes.Ldloc_3 || op == OpCodes.Stloc_3) return 3;
            var lvi = instruction.operand as LocalVariableInfo;
            if (lvi != null) return lvi.LocalIndex;
            var lb = instruction.operand as LocalBuilder;
            if (lb != null) return lb.LocalIndex;
            if (instruction.operand is int) return (int)instruction.operand;
            if (instruction.operand is short) return (short)instruction.operand;
            if (instruction.operand is byte) return (byte)instruction.operand;
            return -1;
        }

        public static CodeInstruction MakeLocalLoad(int index, object originalOperand)
        {
            if (originalOperand is LocalVariableInfo || originalOperand is LocalBuilder)
            {
                return new CodeInstruction(OpCodes.Ldloc, originalOperand);
            }
            if (index >= 0)
            {
                return new CodeInstruction(OpCodes.Ldloc_S, (byte)index);
            }
            return new CodeInstruction(OpCodes.Ldloc, originalOperand);
        }

        public static bool TryFindLocalLoad(List<CodeInstruction> source, int index, out CodeInstruction load)
        {
            foreach (var instruction in source)
            {
                if (IsLocalLoad(instruction) && LocalIndex(instruction) == index)
                {
                    load = instruction;
                    return true;
                }
            }
            load = null;
            return false;
        }

        public static CodeInstruction CloneWith(CodeInstruction original, OpCode opcode, object operand)
        {
            var replacement = new CodeInstruction(opcode, operand);
            replacement.labels.AddRange(original.labels);
            replacement.blocks.AddRange(original.blocks);
            return replacement;
        }

        public static int ArgIndex(CodeInstruction instruction)
        {
            var op = instruction.opcode;
            if (op == OpCodes.Ldarg_0) return 0;
            if (op == OpCodes.Ldarg_1) return 1;
            if (op == OpCodes.Ldarg_2) return 2;
            if (op == OpCodes.Ldarg_3) return 3;
            if (op == OpCodes.Ldarg || op == OpCodes.Ldarg_S)
            {
                if (instruction.operand is byte) return (byte)instruction.operand;
                if (instruction.operand is short) return (short)instruction.operand;
                if (instruction.operand is int) return (int)instruction.operand;
            }
            return -1;
        }

        public static CodeInstruction MakeArgLoad(List<CodeInstruction> source, int index)
        {
            foreach (var instruction in source)
            {
                if (ArgIndex(instruction) == index)
                    return new CodeInstruction(instruction.opcode, instruction.operand);
            }
            return new CodeInstruction(OpCodes.Ldarg_S, (byte)index);
        }

        public static IEnumerable<CodeInstruction> ReplaceFloatWithGetter(
            IEnumerable<CodeInstruction> instructions,
            float value,
            MethodInfo getter,
            int expectedCount
        )
        {
            var source = new List<CodeInstruction>(instructions);
            if (getter == null) return source;
            var result = new List<CodeInstruction>(source.Count);
            int replaced = 0;
            foreach (var instruction in source)
            {
                float operand;
                if (
                    instruction.opcode == OpCodes.Ldc_R4
                    && instruction.operand is float
                    && Math.Abs((operand = (float)instruction.operand) - value) < 0.00001f
                )
                {
                    result.Add(CloneWith(instruction, OpCodes.Call, getter));
                    replaced++;
                }
                else
                {
                    result.Add(instruction);
                }
            }
            if (expectedCount >= 0 && replaced != expectedCount)
            {
                Plugin.Instance?.Log.LogWarning(
                    "[Rules] "
                        + getter.DeclaringType?.Name
                        + "."
                        + getter.Name
                        + ": expected "
                        + expectedCount
                        + " float "
                        + value
                        + " constant(s), found "
                        + replaced
                );
                return source;
            }
            return result;
        }

        public static IEnumerable<CodeInstruction> ReplaceIntWithGetter(
            IEnumerable<CodeInstruction> instructions,
            int value,
            MethodInfo getter,
            int expectedCount
        )
        {
            var source = new List<CodeInstruction>(instructions);
            if (getter == null) return source;
            var result = new List<CodeInstruction>(source.Count);
            int replaced = 0;
            foreach (var instruction in source)
            {
                int operand;
                if (
                    (instruction.opcode == OpCodes.Ldc_I4
                        || instruction.opcode == OpCodes.Ldc_I4_S)
                    && TryIntOperand(instruction.operand, out operand)
                    && operand == value
                )
                {
                    result.Add(CloneWith(instruction, OpCodes.Call, getter));
                    replaced++;
                }
                else
                {
                    result.Add(instruction);
                }
            }
            if (expectedCount >= 0 && replaced != expectedCount)
            {
                Plugin.Instance?.Log.LogWarning(
                    "[Rules] "
                        + getter.DeclaringType?.Name
                        + "."
                        + getter.Name
                        + ": expected "
                        + expectedCount
                        + " int "
                        + value
                        + " constant(s), found "
                        + replaced
                );
                return source;
            }
            return result;
        }

        private static bool TryIntOperand(object operand, out int value)
        {
            if (operand is int)
            {
                value = (int)operand;
                return true;
            }
            if (operand is short)
            {
                value = (short)operand;
                return true;
            }
            if (operand is sbyte)
            {
                value = (sbyte)operand;
                return true;
            }
            if (operand is byte)
            {
                value = (byte)operand;
                return true;
            }
            value = 0;
            return false;
        }
    }
}
