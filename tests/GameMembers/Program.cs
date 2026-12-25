// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

/// <summary>
/// 使い方: GameMembers &lt;LoMScenarioAddon.dll&gt; &lt;ゲームのフォルダ&gt;
/// 名前が文字列で書かれた参照はコンパイラが確かめないので、ゲームの更新で項目が消えたり型が変わったりしても、動かすまで分からない。
/// プラグインの IL を上から順にたどって「どの型の・どの名前に・何を入れるか」を割り出し、ゲームの DLL と突き合わせる。
/// 名前を引数で受け取って入れるだけの補助メソッドは、1 度目の走査で見つけておき、2 度目に呼び出し側の名前で確かめる。
/// </summary>
internal static class Program
{
    private static readonly List<string> Problems = new List<string>();
    private static readonly HashSet<string> Unchecked = new HashSet<string>();
    // 補助メソッド → (入れる先の型, 名前の引数の番号, 値の引数の番号)
    private static readonly Dictionary<string, List<(TypeReference Type, int Name, int Value)>> Helpers =
        new Dictionary<string, List<(TypeReference, int, int)>>();
    private static bool _collecting;
    private static int _checked;

    private static int Main(string[] args)
    {
        string plugin = args[0], game = args[1];
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.Combine(game, "Mortal_Data", "Managed"));
        resolver.AddSearchDirectory(Path.Combine(game, "BepInEx", "core"));
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(plugin)));
        var module = ModuleDefinition.ReadModule(plugin, new ReaderParameters { AssemblyResolver = resolver });
        var methods = module.GetTypes().SelectMany(t => t.Methods).ToList();
        foreach (var method in methods)
            CheckPatchTargets(method);
        // 補助メソッドを呼ぶ補助メソッドまで拾うため、集める走査は 2 度行う
        foreach (bool collecting in new[] { true, true, false })
        {
            _collecting = collecting;
            foreach (var method in methods.Where(m => m.HasBody))
                new Walker(method).Run();
        }
        foreach (var name in Unchecked.OrderBy(n => n, StringComparer.Ordinal))
            Console.WriteLine("  名前か型が実行時に決まるので確かめていない: " + name);
        foreach (var problem in Problems)
            Console.WriteLine("NG " + problem);
        Console.WriteLine($"本編の項目 {_checked} 件を確認、問題 {Problems.Count} 件、対象外 {Unchecked.Count} 件");
        return Problems.Count == 0 && _checked > 0 ? 0 : 1;
    }

    // ---- 割り込む先 (HarmonyPatch) ----

    private static void CheckPatchTargets(MethodDefinition method)
    {
        foreach (var attribute in method.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch"))
        {
            var types = attribute.ConstructorArguments.Where(a => a.Type.FullName == "System.Type").Select(a => (TypeReference)a.Value).ToList();
            string name = attribute.ConstructorArguments.Where(a => a.Type.FullName == "System.String").Select(a => (string)a.Value).FirstOrDefault();
            string where = $"{method.DeclaringType.Name}.{method.Name}";
            if (types.Count == 0 || name == null)
            {
                Unchecked.Add(where + " (HarmonyPatch)");
                continue;
            }
            var arguments = attribute.ConstructorArguments.Where(a => a.Value is CustomAttributeArgument[]).SelectMany(a => (CustomAttributeArgument[])a.Value)
                .Where(a => a.Type.FullName == "System.Type").Select(a => ((TypeReference)a.Value).FullName).ToList();
            // Harmony は、書かれた型そのものにあるメソッドだけを探す (基底クラスは見ない)
            var targets = Hierarchy(types[0]).Take(1).SelectMany(t => t.Methods).Where(m => m.Name == name).ToList();
            if (arguments.Count > 0)
                targets = targets.Where(m => m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(arguments)).ToList();
            _checked++;
            if (targets.Count == 0)
                Problems.Add($"{where}: {types[0].Name}.{name}({string.Join(", ", arguments)}) が無い");
            else if (targets.Count > 1)
                Problems.Add($"{where}: {types[0].Name}.{name} が {targets.Count} 個あり、引数の型の指定が要る");
            else
                CheckPatchParameters(where, method, targets[0]);
        }
    }

    // __instance や ___field 以外の引数は、割り込む先の引数と同じ名前でないと渡されない
    private static void CheckPatchParameters(string where, MethodDefinition patch, MethodDefinition target)
    {
        foreach (var parameter in patch.Parameters.Where(p => !p.Name.StartsWith("__")))
        {
            var same = target.Parameters.FirstOrDefault(p => p.Name == parameter.Name);
            if (same == null)
                Problems.Add($"{where}: {target.DeclaringType.Name}.{target.Name} に引数 '{parameter.Name}' が無い");
            else if (!Accepts(Unwrap(parameter.ParameterType), Unwrap(same.ParameterType)))
                Problems.Add($"{where}: 引数 '{parameter.Name}' の型が違う ({same.ParameterType.Name})");
        }
        // ___ の後ろは、割り込む先のクラスのフィールドの名前
        foreach (var parameter in patch.Parameters.Where(p => p.Name.StartsWith("___")))
            CheckMember(where, target.DeclaringType, parameter.Name.Substring("___".Length), false, Unwrap(parameter.ParameterType), true);
        var result = patch.Parameters.FirstOrDefault(p => p.Name == "__result");
        if (result != null && !Accepts(Unwrap(result.ParameterType), target.ReturnType))
            Problems.Add($"{where}: 戻り値の型が違う ({target.ReturnType.Name})");
    }

    private static TypeReference Unwrap(TypeReference type) => type is ByReferenceType reference ? reference.ElementType : type;

    // ---- 名前で触るフィールドとメソッド ----

    private static void CheckMember(string where, TypeReference type, string name, bool method, TypeReference value, bool hasValue)
    {
        if (_collecting)
            return;
        var hierarchy = type != null && !type.IsGenericParameter ? Hierarchy(type).ToList() : null;
        if (hierarchy == null || hierarchy.Count == 0 || name == null)
        {
            Unchecked.Add($"{where} {type?.Name ?? "?"}.{name ?? "?"}");
            return;
        }
        _checked++;
        if (method)
        {
            if (!hierarchy.SelectMany(t => t.Methods).Any(m => m.Name == name))
                Problems.Add($"{where}: メソッド {type.Name}.{name} が無い");
            return;
        }
        var field = hierarchy.SelectMany(t => t.Fields).FirstOrDefault(f => f.Name == name);
        if (field == null)
            Problems.Add($"{where}: フィールド {type.Name}.{name} が無い");
        else if (hasValue && value != null && !Accepts(field.FieldType, value) && Accepts(value, field.FieldType))
            Unchecked.Add($"{where} {type.Name}.{name} (入れる値の型が {value.Name} としか分からない)");
        else if (hasValue && value != null && !Accepts(field.FieldType, value))
            Problems.Add($"{where}: {type.Name}.{name} ({field.FieldType.Name}) に {value.Name} は入らない");
    }

    private static IEnumerable<TypeDefinition> Hierarchy(TypeReference type)
    {
        for (var t = Resolve(type); t != null; t = t.BaseType != null ? Resolve(t.BaseType) : null)
            yield return t;
    }

    private static TypeDefinition Resolve(TypeReference type)
    {
        try
        {
            return type.Resolve();
        }
        catch (AssemblyResolutionException)
        {
            return null;
        }
    }

    /// <summary>field の型に value の型の値を入れられるか。判断できないときは入れられるものとする。</summary>
    private static bool Accepts(TypeReference field, TypeReference value)
    {
        if (field.FullName == value.FullName || field.FullName == "System.Object" || field.IsGenericParameter || value.IsGenericParameter)
            return true;
        if (field.IsArray != value.IsArray)
            return false;
        if (field.IsArray)
            return Accepts(((ArrayType)field).ElementType, ((ArrayType)value).ElementType);
        var target = Resolve(field);
        var types = Hierarchy(value).ToList();
        if (target == null || types.Count == 0)
            return true;
        if (field is GenericInstanceType && value is GenericInstanceType && target.FullName == types[0].FullName)
            return false; // 上で名前が一致しなかったので、型引数が違う
        return types.Any(t => t.FullName == target.FullName || t.Interfaces.Any(i => Resolve(i.InterfaceType)?.FullName == target.FullName));
    }

    /// <summary>スタックに積まれた値について分かっていること。</summary>
    private sealed class Slot
    {
        public TypeReference Type;
        public string Text;          // ldstr
        public TypeReference Token;  // typeof(...)
        public int Argument = -1;    // 引数をそのまま積んだもの
        public bool IsNull;
    }

    /// <summary>メソッドの IL を上から 1 度だけたどる。分岐の合流では、先に着いた側のスタックを使う。</summary>
    private sealed class Walker
    {
        private readonly MethodDefinition _method;
        private readonly Dictionary<Instruction, List<Slot>> _incoming = new Dictionary<Instruction, List<Slot>>();
        private List<Slot> _stack = new List<Slot>();

        public Walker(MethodDefinition method)
        {
            _method = method;
        }

        public void Run()
        {
            foreach (var handler in _method.Body.ExceptionHandlers.Where(h => h.HandlerType == ExceptionHandlerType.Catch))
                _incoming[handler.HandlerStart] = new List<Slot> { new Slot { Type = handler.CatchType } };
            bool reachable = true;
            foreach (var instruction in _method.Body.Instructions)
            {
                if (_incoming.TryGetValue(instruction, out var arrived) && (!reachable || arrived.Count > _stack.Count))
                    _stack = new List<Slot>(arrived);
                else if (!reachable)
                    _stack = new List<Slot>();
                Step(instruction);
                foreach (var target in instruction.Operand is Instruction one ? new[] { one } : instruction.Operand as Instruction[] ?? new Instruction[0])
                    if (!_incoming.ContainsKey(target))
                        _incoming[target] = new List<Slot>(_stack);
                var flow = instruction.OpCode.FlowControl;
                reachable = flow != FlowControl.Branch && flow != FlowControl.Return && flow != FlowControl.Throw;
            }
        }

        private Slot Pop()
        {
            if (_stack.Count == 0)
                return new Slot();
            var top = _stack[_stack.Count - 1];
            _stack.RemoveAt(_stack.Count - 1);
            return top;
        }

        private void Push(TypeReference type) => _stack.Add(new Slot { Type = type });

        private void Step(Instruction i)
        {
            var types = _method.Module.TypeSystem;
            switch (i.OpCode.Code)
            {
                case Code.Ldstr:
                    _stack.Add(new Slot { Type = types.String, Text = (string)i.Operand });
                    return;
                case Code.Ldtoken:
                    _stack.Add(new Slot { Token = i.Operand as TypeReference });
                    return;
                case Code.Ldnull:
                    _stack.Add(new Slot { IsNull = true });
                    return;
                case Code.Dup:
                    var copy = Pop();
                    _stack.Add(copy);
                    _stack.Add(copy);
                    return;
                case Code.Ldarg_0:
                case Code.Ldarg_1:
                case Code.Ldarg_2:
                case Code.Ldarg_3:
                    PushArgument(i.OpCode.Code - Code.Ldarg_0);
                    return;
                case Code.Ldarg:
                case Code.Ldarg_S:
                case Code.Ldarga:
                case Code.Ldarga_S:
                    PushParameter((ParameterDefinition)i.Operand);
                    return;
                case Code.Ldloc_0:
                case Code.Ldloc_1:
                case Code.Ldloc_2:
                case Code.Ldloc_3:
                    Push(_method.Body.Variables[i.OpCode.Code - Code.Ldloc_0].VariableType);
                    return;
                case Code.Ldloc:
                case Code.Ldloc_S:
                case Code.Ldloca:
                case Code.Ldloca_S:
                    Push(((VariableDefinition)i.Operand).VariableType);
                    return;
                case Code.Ldfld:
                case Code.Ldflda:
                    Pop();
                    Push(((FieldReference)i.Operand).FieldType);
                    return;
                case Code.Ldsfld:
                case Code.Ldsflda:
                    Push(((FieldReference)i.Operand).FieldType);
                    return;
                case Code.Box:
                case Code.Castclass:
                case Code.Isinst:
                case Code.Unbox_Any:
                    Pop();
                    Push((TypeReference)i.Operand);
                    return;
                case Code.Newarr:
                    Pop();
                    Push(new ArrayType((TypeReference)i.Operand));
                    return;
                case Code.Ldelem_Ref:
                    Pop();
                    var array = Pop().Type as ArrayType;
                    Push(array?.ElementType);
                    return;
                case Code.Newobj:
                case Code.Call:
                case Code.Callvirt:
                    Call(i, (MethodReference)i.Operand);
                    return;
                case Code.Leave:
                case Code.Leave_S:
                case Code.Ret:
                    _stack.Clear();
                    return;
            }
            for (int n = Pops(i.OpCode.StackBehaviourPop); n > 0; n--)
                Pop();
            for (int n = Pushes(i.OpCode.StackBehaviourPush); n > 0; n--)
                Push(null);
        }

        private void PushArgument(int index)
        {
            if (_method.HasThis && index == 0)
                Push(_method.DeclaringType);
            else
                PushParameter(_method.Parameters[index - (_method.HasThis ? 1 : 0)]);
        }

        private void PushParameter(ParameterDefinition parameter)
        {
            _stack.Add(new Slot { Type = parameter.ParameterType, Argument = parameter.Index });
        }

        private void Call(Instruction i, MethodReference called)
        {
            var arguments = new Slot[called.Parameters.Count];
            for (int n = arguments.Length - 1; n >= 0; n--)
                arguments[n] = Pop();
            if (i.OpCode.Code == Code.Newobj)
            {
                Push(called.DeclaringType);
                return;
            }
            if (called.HasThis)
                arguments = new[] { Pop() }.Concat(arguments).ToArray();

            string name = called.DeclaringType.Name + "." + called.Name;
            string where = $"{_method.DeclaringType.Name}.{_method.Name}";
            if (name == "Type.GetTypeFromHandle")
            {
                _stack.Add(new Slot { Type = called.ReturnType, Token = arguments[0].Token });
                return;
            }
            if (Helpers.TryGetValue(called.Resolve()?.FullName ?? "", out var helpers))
            {
                foreach (var helper in helpers.ToList())
                {
                    var value = helper.Value >= 0 ? arguments[helper.Value] : null;
                    if (!IsHelper(helper.Type, arguments[helper.Name], value))
                        CheckMember(where, helper.Type, arguments[helper.Name].Text, false, value?.Type, value != null && !value.IsNull);
                }
            }
            if (name == "CharacterRegistry.SetField" && !IsHelper(arguments[0].Type, arguments[1], arguments[2]))
                CheckMember(where, arguments[0].Type, arguments[1].Text, false, arguments[2].Type, !arguments[2].IsNull);
            else if ((name == "AccessTools.Field" || name == "Type.GetField") && !IsHelper(arguments[0].Token, arguments[1], null))
                CheckMember(where, arguments[0].Token, arguments[1].Text, false, null, false);
            else if (name == "AccessTools.Method" || name == "Type.GetMethod")
                CheckMember(where, arguments[0].Token, arguments[1].Text, true, null, false);
            if (called.ReturnType.FullName != "System.Void")
                Push(ReturnType(called));
        }

        /// <summary>このメソッドが、受け取った名前のフィールドに触る補助メソッドなら覚えておく。</summary>
        private bool IsHelper(TypeReference type, Slot name, Slot value)
        {
            if (type == null || type.FullName == "System.Object" || type.IsGenericParameter || name.Argument < 0 || !_method.IsStatic)
                return false;
            if (_collecting)
            {
                if (!Helpers.TryGetValue(_method.FullName, out var list))
                    Helpers[_method.FullName] = list = new List<(TypeReference, int, int)>();
                var helper = (type, name.Argument, value != null ? value.Argument : -1);
                if (!list.Contains(helper))
                    list.Add(helper);
            }
            return true;
        }

        private static TypeReference ReturnType(MethodReference called)
        {
            var type = called.ReturnType;
            // ジェネリックの T、T[]、List<T> などを、呼び出しに書かれた型に置き換える
            return Substitute(type, called as GenericInstanceMethod, called.DeclaringType as GenericInstanceType);
        }

        private static TypeReference Substitute(TypeReference type, GenericInstanceMethod method, GenericInstanceType owner)
        {
            if (type is GenericParameter parameter)
            {
                var arguments = parameter.Type == GenericParameterType.Method ? method?.GenericArguments : owner?.GenericArguments;
                return arguments != null && parameter.Position < arguments.Count ? arguments[parameter.Position] : type;
            }
            if (type is ArrayType array)
                return new ArrayType(Substitute(array.ElementType, method, owner));
            if (type is GenericInstanceType generic)
            {
                var result = new GenericInstanceType(generic.ElementType);
                foreach (var argument in generic.GenericArguments)
                    result.GenericArguments.Add(Substitute(argument, method, owner));
                return result;
            }
            return type;
        }

        private static int Pops(StackBehaviour behaviour)
        {
            switch (behaviour)
            {
                case StackBehaviour.Pop0:
                case StackBehaviour.Varpop:
                    return 0;
                case StackBehaviour.Pop1:
                case StackBehaviour.Popi:
                case StackBehaviour.Popref:
                    return 1;
                case StackBehaviour.Pop1_pop1:
                case StackBehaviour.Popi_pop1:
                case StackBehaviour.Popi_popi:
                case StackBehaviour.Popi_popi8:
                case StackBehaviour.Popi_popr4:
                case StackBehaviour.Popi_popr8:
                case StackBehaviour.Popref_pop1:
                case StackBehaviour.Popref_popi:
                    return 2;
                default:
                    return behaviour == StackBehaviour.PopAll ? int.MaxValue : 3;
            }
        }

        private static int Pushes(StackBehaviour behaviour)
        {
            switch (behaviour)
            {
                case StackBehaviour.Push0:
                case StackBehaviour.Varpush:
                    return 0;
                case StackBehaviour.Push1_push1:
                    return 2;
                default:
                    return 1;
            }
        }
    }
}
