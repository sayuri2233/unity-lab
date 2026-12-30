using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;

namespace AssetCourse.Stage035.Editor
{
    /// <summary>直接读 DLL 文件里的类型、方法和 IL，不需要把它加载进来。</summary>
    public static class DllReader
    {
        /// <summary>DLL 里的全部类型和方法，写成 "Damage"、"Damage.Calculate"。</summary>
        public static HashSet<string> Names(string dll) => Read(dll, reader =>
        {
            var names = new HashSet<string>();
            foreach (var type in reader.TypeDefinitions.Select(reader.GetTypeDefinition))
            {
                var name = reader.GetString(type.Name);
                names.Add(name);
                foreach (var method in type.GetMethods())
                    names.Add(name + "." + reader.GetString(reader.GetMethodDefinition(method).Name));
            }
            return names;
        });

        /// <summary>把一个方法的 IL 写成可读的文本；没有这个方法时返回 null。</summary>
        public static string Il(string dll, string typeName, string methodName)
        {
            using var pe = new PEReader(File.OpenRead(dll));
            var reader = pe.GetMetadataReader();
            foreach (var type in reader.TypeDefinitions.Select(reader.GetTypeDefinition).Where(t => reader.GetString(t.Name) == typeName))
            foreach (var method in type.GetMethods().Select(reader.GetMethodDefinition).Where(m => reader.GetString(m.Name) == methodName))
                return Disassemble(reader, pe.GetMethodBody(method.RelativeVirtualAddress).GetILBytes());
            return null;
        }

        static T Read<T>(string dll, Func<MetadataReader, T> read)
        {
            using var pe = new PEReader(File.OpenRead(dll));
            return read(pe.GetMetadataReader());
        }

        static string Disassemble(MetadataReader reader, byte[] il)
        {
            var codes = typeof(OpCodes).GetFields().Select(f => f.GetValue(null)).OfType<OpCode>().ToDictionary(c => c.Value);
            var text = new StringBuilder();
            for (var i = 0; i < il.Length;)
            {
                var start = i;
                short value = il[i++];
                if (value == 0xFE) // 两个字节的指令都以 FE 开头
                    value = unchecked((short)(0xFE00 | il[i++]));
                var code = codes[value];
                text.Append($"IL_{start:x4}  {code.Name,-12}");
                switch (code.OperandType)
                {
                    case OperandType.InlineNone: break;
                    case OperandType.ShortInlineBrTarget: text.Append($"IL_{i + 1 + (sbyte)il[i]:x4}"); i += 1; break;
                    case OperandType.InlineBrTarget: text.Append($"IL_{i + 4 + BitConverter.ToInt32(il, i):x4}"); i += 4; break;
                    case OperandType.ShortInlineI: text.Append((sbyte)il[i]); i += 1; break;
                    case OperandType.ShortInlineVar: text.Append(il[i]); i += 1; break;
                    case OperandType.InlineVar: i += 2; break;
                    case OperandType.InlineI: text.Append(BitConverter.ToInt32(il, i)); i += 4; break;
                    case OperandType.ShortInlineR: text.Append(BitConverter.ToSingle(il, i)); i += 4; break;
                    case OperandType.InlineI8: case OperandType.InlineR: i += 8; break;
                    case OperandType.InlineSwitch: i += 4 + 4 * BitConverter.ToInt32(il, i); break;
                    default: text.Append(NameOf(reader, BitConverter.ToInt32(il, i))); i += 4; break;
                }
                text.AppendLine();
            }
            return text.ToString();
        }

        static string NameOf(MetadataReader reader, int token)
        {
            if (token >> 24 == 0x70)
                return "\"" + reader.GetUserString(MetadataTokens.UserStringHandle(token & 0xFFFFFF)) + "\"";
            var handle = MetadataTokens.EntityHandle(token);
            return handle.Kind switch
            {
                HandleKind.MethodDefinition => reader.GetString(reader.GetMethodDefinition((MethodDefinitionHandle)handle).Name),
                HandleKind.MemberReference => reader.GetString(reader.GetMemberReference((MemberReferenceHandle)handle).Name),
                HandleKind.TypeDefinition => reader.GetString(reader.GetTypeDefinition((TypeDefinitionHandle)handle).Name),
                HandleKind.TypeReference => reader.GetString(reader.GetTypeReference((TypeReferenceHandle)handle).Name),
                HandleKind.FieldDefinition => reader.GetString(reader.GetFieldDefinition((FieldDefinitionHandle)handle).Name),
                _ => handle.Kind.ToString()
            };
        }
    }
}
