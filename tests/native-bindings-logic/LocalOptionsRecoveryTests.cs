using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

internal static class LocalOptionsRecoveryTests
{
    internal static void Run(string root)
    {
        try
        {
            LocalOptionsRecovery.ConfigureUnsupportedKeys(null);
            LocalOptionsRecovery.OnFault = null;
            string[] original = { "missing separator", "=no key", " \t=empty key", "missingValue=", "emptyValue= \t", "=",
                "  # comment unchanged", " ", "vsync=1", "unknownOption=a=b", "locale=zhCN", "ScreenshakeEnabled=False" };
            var lines = original;
            LocalOptionsRecovery.SkipMalformedOptionLines(ref lines);
            if (lines.Take(6).Any(line => line != "")
                || !lines.Skip(6).SequenceEqual(original.Skip(6)) || original[0] != "missing separator")
                throw new Exception("Malformed entries must reach the native loader as skipped blanks, with valid lines intact.");
            if (!LocalOptionsRecovery.HasOptionAssignment("key==value") || LocalOptionsRecovery.HasOptionAssignment("key= "))
                throw new Exception("Single-line updates must skip only malformed assignments.");

            foreach (Type supported in new[] { typeof(bool), typeof(int), typeof(long), typeof(ulong), typeof(float), typeof(string) })
                if (!LocalOptionsRecovery.IsSupportedOptionType(supported))
                    throw new Exception("Expected supported LocalOptions primitive type: " + supported.Name);
            foreach (Type unsupported in new[] { typeof(object), typeof(DateTime), typeof(int[]) })
                if (LocalOptionsRecovery.IsSupportedOptionType(unsupported))
                    throw new Exception("Expected unsupported LocalOptions type: " + unsupported.Name);
            if (LocalOptionsRecovery.IsSupportedOptionType(null))
                throw new Exception("Null type must not be accepted as a LocalOptions primitive.");

            // Finalizer safety net: an unexpected KeyNotFoundException inside LoadAllLines recovers instead of aborting PreInitialization.
            string loggedFault = null;
            LocalOptionsRecovery.OnFault = msg => loggedFault = msg;
            bool loadResult = false;
            Exception remaining = LocalOptionsRecovery.RecoverLoadAllLinesException(
                new KeyNotFoundException("untyped Option in s_typeMap"), ref loadResult);
            if (remaining != null || !loadResult || loggedFault == null || !loggedFault.Contains("KeyNotFoundException", StringComparison.Ordinal))
                throw new Exception("LoadAllLines finalizer must swallow non-OOM exceptions, mark load true, and log warning (#588).");
            bool oomResult = false;
            var oom = new OutOfMemoryException();
            if (!ReferenceEquals(LocalOptionsRecovery.RecoverLoadAllLinesException(oom, ref oomResult), oom) || oomResult)
                throw new Exception("LoadAllLines finalizer must never swallow OutOfMemoryException.");

            VerifyAgainstClientAssembly(root);
        }
        finally
        {
            LocalOptionsRecovery.ConfigureUnsupportedKeys(null);
            LocalOptionsRecovery.OnFault = null;
        }
        Console.WriteLine("PASS local options recovery: malformed and real untyped client Option lines blanked, Vibration/ScreenShake preserved (#588)");
    }

    // Client-backed verification (#588): reads real Option, ClientOption, OptionDataTables..cctor, OptionsMenu.ToggleScreenShake,
    // and LocalOptions.LoadLine metadata from references/game/Assembly-CSharp.dll when available.
    private static void VerifyAgainstClientAssembly(string root)
    {
        string clientDll = Path.Combine(root, "references/game/Assembly-CSharp.dll");
        if (!File.Exists(clientDll))
        {
            LocalOptionsRecovery.ConfigureUnsupportedKeys(new[] { "hasseenforge", "hasstartedadeck" });
            string[] synthetic = { "ScreenshakeEnabled=False", "hasseenforge=True", "hasstartedadeck=True", "customKey=1" };
            LocalOptionsRecovery.SkipMalformedOptionLines(ref synthetic);
            if (synthetic[0] != "ScreenshakeEnabled=False" || synthetic[1] != "" || synthetic[2] != "" || synthetic[3] != "customKey=1")
                throw new Exception("Synthetic untyped Option keys must be blanked while ScreenshakeEnabled=False survives.");
            Console.WriteLine("SKIP client-backed LocalOptions metadata check (references/game/Assembly-CSharp.dll absent)");
            return;
        }

        using var pe = new PEReader(File.OpenRead(clientDll));
        var md = pe.GetMetadataReader();

        TypeDefinition FindTopType(string name) =>
            md.TypeDefinitions.Select(md.GetTypeDefinition)
                .Single(t => t.GetDeclaringType().IsNil && md.GetString(t.Namespace).Length == 0 && md.GetString(t.Name) == name);

        // 1. Read all Option enum members, their numeric constants, and their [Description("...")] strings (what EnumUtils.GetString returns).
        var optionDef = FindTopType("Option");
        var optionByValue = new Dictionary<int, (string Name, string Description)>();
        var optionValueByName = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var fh in optionDef.GetFields())
        {
            var f = md.GetFieldDefinition(fh);
            if ((f.Attributes & FieldAttributes.Literal) == 0 || f.GetDefaultValue().IsNil) continue;
            string name = md.GetString(f.Name);
            var constant = md.GetConstant(f.GetDefaultValue());
            int val = md.GetBlobReader(constant.Value).ReadInt32();
            string desc = ReadDescriptionAttribute(md, f.GetCustomAttributes()) ?? name;
            optionByValue[val] = (name, desc);
            optionValueByName[name] = val;
        }

        if (!optionValueByName.TryGetValue("SCREEN_SHAKE_ENABLED", out int screenShakeValue)
            || optionByValue[screenShakeValue].Description != "ScreenshakeEnabled")
            throw new Exception("Expected Option.SCREEN_SHAKE_ENABLED with Description(\"ScreenshakeEnabled\") in client assembly.");
        if (!optionValueByName.TryGetValue("SPECTATOR_OPEN_JOIN", out int spectatorValue)
            || optionByValue[spectatorValue].Description != "spectatoropenjoin")
            throw new Exception("Expected Option.SPECTATOR_OPEN_JOIN with Description(\"spectatoropenjoin\") in client assembly.");

        // 2. Verify ClientOption mirrors SCREEN_SHAKE_ENABLED (so Options.SetBool writes "ScreenshakeEnabled=False" via LocalOptions.Save).
        var clientOptionNames = FindTopType("ClientOption").GetFields().Select(md.GetFieldDefinition)
            .Where(f => (f.Attributes & FieldAttributes.Literal) != 0)
            .Select(f => md.GetString(f.Name))
            .ToHashSet(StringComparer.Ordinal);
        if (!clientOptionNames.Contains("SCREEN_SHAKE_ENABLED"))
            throw new Exception("Expected ClientOption.SCREEN_SHAKE_ENABLED in client assembly.");

        // 3. Verify OptionsMenu.ToggleScreenShake passes Option.SCREEN_SHAKE_ENABLED's exact enum value to Options.SetBool.
        var toggleMethod = FindTopType("OptionsMenu").GetMethods().Select(md.GetMethodDefinition)
            .Single(m => md.GetString(m.Name) == "ToggleScreenShake");
        if (!LoadsIntConstant(pe, toggleMethod, screenShakeValue))
            throw new Exception("OptionsMenu.ToggleScreenShake no longer loads Option.SCREEN_SHAKE_ENABLED.");

        // 4. Parse OptionDataTables..cctor IL to extract every Option integer key registered in OptionDataTables.s_typeMap.
        var tablesCctor = FindTopType("OptionDataTables").GetMethods().Select(md.GetMethodDefinition)
            .Single(m => md.GetString(m.Name) == ".cctor");
        HashSet<int> typedOptionValues = ExtractTypeMapKeys(pe, md, tablesCctor);
        if (!typedOptionValues.Contains(screenShakeValue))
            throw new Exception("OptionDataTables.s_typeMap must contain Option.SCREEN_SHAKE_ENABLED.");
        // Raw OptionDataTables.s_typeMap omits SPECTATOR_OPEN_JOIN; OfflineProbe registers s_typeMap[SpectatorOpenJoin] = typeof(bool)
        // right before calling ConfigureUnsupportedOptionKeys().
        if (typedOptionValues.Contains(spectatorValue))
            throw new Exception("Option.SPECTATOR_OPEN_JOIN unexpectedly entered native OptionDataTables.s_typeMap.");
        typedOptionValues.Add(spectatorValue);

        // 5. Establish the real native black-screen failure set: Option enum members whose EnumUtils.GetString key is in
        // LocalOptions.m_cachedOptionDescriptions yet absent from OptionDataTables.s_typeMap (causing LocalOptions.LoadLine
        // to throw KeyNotFoundException at `OptionDataTables.s_typeMap[value]` during HearthstoneApplication.PreInitialization).
        var untypedKeys = new List<string>();
        var typedClientLines = new List<string>();
        foreach (var kv in optionByValue)
        {
            if (kv.Value.Name == "INVALID") continue;
            if (!typedOptionValues.Contains(kv.Key))
                untypedKeys.Add(kv.Value.Description);
            else if (clientOptionNames.Contains(kv.Value.Name))
                typedClientLines.Add(kv.Value.Description + "=1");
        }
        if (untypedKeys.Count < 100 || !untypedKeys.Contains("hasseenforge") || !untypedKeys.Contains("hasstartedadeck"))
            throw new Exception("Expected >100 real untyped Option descriptions (including hasseenforge, hasstartedadeck) in client assembly; got " + untypedKeys.Count);

        // 6. Prove ConfigureUnsupportedKeys + SkipMalformedOptionLines blanks every single real untyped client Option line
        // while preserving ScreenshakeEnabled=False, spectatoropenjoin=False, and every typed ClientOption line!
        LocalOptionsRecovery.ConfigureUnsupportedKeys(untypedKeys);
        var fileLines = new List<string> { "ScreenshakeEnabled=False", "spectatoropenjoin=False" };
        fileLines.AddRange(typedClientLines);
        int validPrefixCount = fileLines.Count;
        foreach (string untyped in untypedKeys)
            fileLines.Add(untyped + "=True");

        string[] candidate = fileLines.ToArray();
        LocalOptionsRecovery.SkipMalformedOptionLines(ref candidate);
        for (int i = 0; i < validPrefixCount; i++)
            if (candidate[i] != fileLines[i])
                throw new Exception("Valid client option line was unexpectedly blanked: " + fileLines[i]);
        for (int i = validPrefixCount; i < candidate.Length; i++)
            if (candidate[i].Length != 0)
                throw new Exception("Real untyped client Option line was NOT blanked (would throw KeyNotFoundException in LoadLine): " + fileLines[i]);
    }

    private static string ReadDescriptionAttribute(MetadataReader md, CustomAttributeHandleCollection attrs)
    {
        foreach (var ah in attrs)
        {
            var attr = md.GetCustomAttribute(ah);
            string ctorOwner = null;
            if (attr.Constructor.Kind == HandleKind.MemberReference)
            {
                var parent = md.GetMemberReference((MemberReferenceHandle)attr.Constructor).Parent;
                if (parent.Kind == HandleKind.TypeReference)
                    ctorOwner = md.GetString(md.GetTypeReference((TypeReferenceHandle)parent).Name);
            }
            else if (attr.Constructor.Kind == HandleKind.MethodDefinition)
            {
                ctorOwner = md.GetString(md.GetTypeDefinition(md.GetMethodDefinition((MethodDefinitionHandle)attr.Constructor).GetDeclaringType()).Name);
            }
            if (ctorOwner != "DescriptionAttribute") continue;
            var reader = md.GetBlobReader(attr.Value);
            if (reader.ReadUInt16() != 1) continue;
            return reader.ReadSerializedString();
        }
        return null;
    }

    private static bool LoadsIntConstant(PEReader pe, MethodDefinition method, int expected) =>
        ReadIntLoadsAndCalls(pe, method).Any(item => item.IntValue == expected);

    private static HashSet<int> ExtractTypeMapKeys(PEReader pe, MetadataReader md, MethodDefinition cctor)
    {
        // OptionDataTables..cctor initializes s_typeMap FIRST (pushing <option int>, ldtoken <Type>, GetTypeFromHandle, Add),
        // then stores s_typeMap via stsfld OptionDataTables.s_typeMap before building s_defaultsMap.
        var keys = new HashSet<int>();
        int? lastInt = null;
        foreach (var item in ReadIntLoadsAndCalls(pe, cctor))
        {
            if (item.IntValue.HasValue)
            {
                lastInt = item.IntValue.Value;
                continue;
            }
            if (item.Op == OpCodes.Stsfld && item.Handle.Kind == HandleKind.FieldDefinition)
            {
                string fieldName = md.GetString(md.GetFieldDefinition((FieldDefinitionHandle)item.Handle).Name);
                if (fieldName == "s_typeMap") break;
            }
            else if ((item.Op == OpCodes.Call || item.Op == OpCodes.Callvirt) && lastInt.HasValue)
            {
                string methodName = item.Handle.Kind switch
                {
                    HandleKind.MethodDefinition => md.GetString(md.GetMethodDefinition((MethodDefinitionHandle)item.Handle).Name),
                    HandleKind.MemberReference => md.GetString(md.GetMemberReference((MemberReferenceHandle)item.Handle).Name),
                    _ => null
                };
                if (methodName == "Add")
                {
                    keys.Add(lastInt.Value);
                    lastInt = null;
                }
            }
        }
        return keys;
    }

    private static IEnumerable<(OpCode Op, int? IntValue, EntityHandle Handle)> ReadIntLoadsAndCalls(PEReader pe, MethodDefinition method)
    {
        var opcodes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(OpCode)).Select(f => (OpCode)f.GetValue(null)!)
            .ToDictionary(op => unchecked((ushort)op.Value));
        byte[] il = pe.GetMethodBody(method.RelativeVirtualAddress).GetILBytes()!;
        for (int offset = 0; offset < il.Length;)
        {
            ushort code = il[offset++];
            if (code == 0xfe) code = (ushort)(0xfe00 | il[offset++]);
            OpCode op = opcodes[code];
            int? val = null;
            EntityHandle handle = default;
            if (op == OpCodes.Ldc_I4_M1) val = -1;
            else if (op == OpCodes.Ldc_I4_0) val = 0;
            else if (op == OpCodes.Ldc_I4_1) val = 1;
            else if (op == OpCodes.Ldc_I4_2) val = 2;
            else if (op == OpCodes.Ldc_I4_3) val = 3;
            else if (op == OpCodes.Ldc_I4_4) val = 4;
            else if (op == OpCodes.Ldc_I4_5) val = 5;
            else if (op == OpCodes.Ldc_I4_6) val = 6;
            else if (op == OpCodes.Ldc_I4_7) val = 7;
            else if (op == OpCodes.Ldc_I4_8) val = 8;
            else if (op == OpCodes.Ldc_I4_S) val = unchecked((sbyte)il[offset]);
            else if (op == OpCodes.Ldc_I4) val = BitConverter.ToInt32(il, offset);
            else if (op.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineTok or OperandType.InlineType)
                handle = MetadataTokens.EntityHandle(BitConverter.ToInt32(il, offset));

            offset += op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, offset),
                _ => 4
            };
            yield return (op, val, handle);
        }
    }
}
