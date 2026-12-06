// Reads [AddInPlugin(AddInLocation.X)] from a DLL via System.Reflection.Metadata only.
// Never calls Assembly.Load / LoadFrom / ReflectionOnlyLoad (MD plugin rules 2.6.1).
// Author: MD (Mayank Dholariya)
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace MDTabCount
{
    public sealed class AddInRecord
    {
        public string TypeName;
        public AddInLocationKind Location;
        public string RawLocationName;
    }

    public sealed class DllScanResult
    {
        public string Path;
        public bool ReadFailed;
        public string Error;
        public readonly List<AddInRecord> AddIns = new List<AddInRecord>();
    }

    public static class AddInAttributeReader
    {
        public static DllScanResult Read(string path)
        {
            var result = new DllScanResult { Path = path };
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                result.ReadFailed = true;
                result.Error = "File not found";
                return result;
            }

            try
            {
                using (var fs = File.OpenRead(path))
                using (var pe = new PEReader(fs, PEStreamOptions.PrefetchEntireImage))
                {
                    if (!pe.HasMetadata)
                    {
                        result.ReadFailed = true;
                        result.Error = "No managed metadata";
                        return result;
                    }

                    var reader = pe.GetMetadataReader();
                    foreach (var th in reader.TypeDefinitions)
                    {
                        var type = reader.GetTypeDefinition(th);
                        foreach (var ah in type.GetCustomAttributes())
                        {
                            AddInRecord rec;
                            if (!TryReadAddInPlugin(reader, reader.GetCustomAttribute(ah), out rec))
                                continue;
                            string ns = reader.GetString(type.Namespace);
                            string name = reader.GetString(type.Name);
                            rec.TypeName = string.IsNullOrEmpty(ns) ? name : ns + "." + name;
                            result.AddIns.Add(rec);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result.ReadFailed = true;
                result.Error = ex.GetType().Name + ": " + ex.Message;
            }

            return result;
        }

        internal static bool TryReadAddInPlugin(MetadataReader reader, CustomAttribute ca, out AddInRecord rec)
        {
            rec = null;
            string typeName, ns;
            if (!TryGetAttributeType(reader, ca.Constructor, out ns, out typeName))
                return false;
            if (!IsAddInPluginAttribute(ns, typeName))
                return false;

            rec = new AddInRecord
            {
                Location = AddInLocationKind.AddIn, // Autodesk default when the attribute is present without a readable value
                RawLocationName = "AddIn"
            };

            try
            {
                var blob = reader.GetBlobReader(ca.Value);
                if (blob.Length < 2) return true;
                ushort prolog = blob.ReadUInt16();
                if (prolog != 1) return true;

                string locName;
                if (TryReadLocationFromCtor(reader, ca.Constructor, ref blob, out locName))
                    ApplyLocation(rec, locName);

                if (blob.RemainingBytes >= 2)
                {
                    ushort named = blob.ReadUInt16();
                    for (int i = 0; i < named && blob.RemainingBytes > 0; i++)
                    {
                        byte kind = blob.ReadByte(); // 0x53 property, 0x54 field
                        if (kind != 0x53 && kind != 0x54) break;
                        byte elem = blob.ReadByte();
                        string propName = blob.ReadSerializedString();
                        string valueName = ReadNamedLocation(elem, ref blob);
                        if (string.Equals(propName, "Location", StringComparison.Ordinal) && valueName != null)
                            ApplyLocation(rec, valueName);
                        else
                            SkipNamedValue(elem, ref blob);
                    }
                }
            }
            catch
            {
                // Keep the default (AddIn) — safe side.
            }

            return true;
        }

        static bool IsAddInPluginAttribute(string ns, string name)
        {
            if (name != "AddInPluginAttribute" && name != "AddInPlugin") return false;
            if (string.IsNullOrEmpty(ns)) return true;
            return string.Equals(ns, "Autodesk.Navisworks.Api.Plugins", StringComparison.Ordinal);
        }

        static bool TryGetAttributeType(MetadataReader reader, EntityHandle ctor, out string ns, out string name)
        {
            ns = "";
            name = "";
            try
            {
                EntityHandle parent;
                if (ctor.Kind == HandleKind.MemberReference)
                {
                    var mr = reader.GetMemberReference((MemberReferenceHandle)ctor);
                    parent = mr.Parent;
                }
                else if (ctor.Kind == HandleKind.MethodDefinition)
                {
                    var md = reader.GetMethodDefinition((MethodDefinitionHandle)ctor);
                    parent = md.GetDeclaringType();
                }
                else return false;

                if (parent.Kind == HandleKind.TypeReference)
                {
                    var tr = reader.GetTypeReference((TypeReferenceHandle)parent);
                    ns = reader.GetString(tr.Namespace);
                    name = reader.GetString(tr.Name);
                    return true;
                }
                if (parent.Kind == HandleKind.TypeDefinition)
                {
                    var td = reader.GetTypeDefinition((TypeDefinitionHandle)parent);
                    ns = reader.GetString(td.Namespace);
                    name = reader.GetString(td.Name);
                    return true;
                }
            }
            catch { }
            return false;
        }

        static bool TryReadLocationFromCtor(MetadataReader reader, EntityHandle ctor, ref BlobReader blob, out string locName)
        {
            locName = null;
            BlobReader sig;
            if (ctor.Kind == HandleKind.MemberReference)
                sig = reader.GetBlobReader(reader.GetMemberReference((MemberReferenceHandle)ctor).Signature);
            else if (ctor.Kind == HandleKind.MethodDefinition)
                sig = reader.GetBlobReader(reader.GetMethodDefinition((MethodDefinitionHandle)ctor).Signature);
            else
                return false;

            byte header = sig.ReadByte();
            // generic param count if generic
            if ((header & 0x10) != 0) sig.ReadCompressedInteger();
            int paramCount = sig.ReadCompressedInteger();
            sig.ReadSignatureTypeCode(); // return type (void)
            if (paramCount < 1) return false;

            // ELEMENT_TYPE_VALUETYPE=0x11, CLASS=0x12, I4=0x08, U4=0x09.
            // SignatureTypeCode has no ValueType/Class members, so read the raw byte.
            byte typeCode = sig.ReadByte();
            if (typeCode == 0x11 || typeCode == 0x12)
                sig.ReadTypeHandle();
            if (typeCode == 0x11 || typeCode == 0x12 || typeCode == 0x08 || typeCode == 0x09)
            {
                if (blob.RemainingBytes >= 4)
                {
                    int raw = blob.ReadInt32();
                    locName = NameFromRaw(raw);
                    return locName != null;
                }
            }
            return false;
        }

        static string ReadNamedLocation(byte elemType, ref BlobReader blob)
        {
            // ELEMENT_TYPE_VALUETYPE = 0x11, I4 = 0x08, ENUM often encoded as valuetype or I4
            if (elemType == 0x11)
            {
                // followed by type def/ref in the named-arg encoding? For enums in named args,
                // the spec uses a Type field then the value. We already consumed 'elem'.
                // Custom attribute named args: if type is Enum, elem is 0x55 ('ENUM') then enum type name then value.
            }
            if (elemType == 0x55) // SERIALIZATION_TYPE_ENUM
            {
                blob.ReadSerializedString(); // enum type name
                if (blob.RemainingBytes >= 4)
                    return NameFromRaw(blob.ReadInt32());
                return null;
            }
            if (elemType == 0x08 && blob.RemainingBytes >= 4)
                return NameFromRaw(blob.ReadInt32());
            return null;
        }

        static void SkipNamedValue(byte elemType, ref BlobReader blob)
        {
            // Best-effort skip so later named args (Location) can still be read.
            try
            {
                switch (elemType)
                {
                    case 0x02: blob.ReadBoolean(); break; // bool
                    case 0x03: blob.ReadByte(); break;
                    case 0x04: blob.ReadSByte(); break;
                    case 0x05: blob.ReadUInt16(); break;
                    case 0x06: blob.ReadInt16(); break;
                    case 0x07: blob.ReadUInt32(); break;
                    case 0x08: blob.ReadInt32(); break;
                    case 0x09: blob.ReadUInt64(); break;
                    case 0x0A: blob.ReadInt64(); break;
                    case 0x0C: blob.ReadDouble(); break;
                    case 0x0D: blob.ReadSingle(); break;
                    case 0x0E: blob.ReadSerializedString(); break;
                    default: break;
                }
            }
            catch { }
        }

        static void ApplyLocation(AddInRecord rec, string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            rec.RawLocationName = name;
            rec.Location = ParseLocation(name);
        }

        public static AddInLocationKind ParseLocation(string name)
        {
            if (string.IsNullOrEmpty(name)) return AddInLocationKind.AddIn;
            if (name == "1" || name.Equals("AddIn", StringComparison.OrdinalIgnoreCase)) return AddInLocationKind.AddIn;
            if (name == "2" || name.Equals("Import", StringComparison.OrdinalIgnoreCase)) return AddInLocationKind.Import;
            if (name == "3" || name.Equals("Export", StringComparison.OrdinalIgnoreCase)) return AddInLocationKind.Export;
            if (name == "0" || name.Equals("None", StringComparison.OrdinalIgnoreCase)) return AddInLocationKind.Other;
            return AddInLocationKind.Other;
        }

        public static string NameFromRaw(int raw)
        {
            // Autodesk.Navisworks.Api.Plugins.AddInLocation (no explicit values):
            // None=0, AddIn=1, Import=2, Export=3, Help=4, CurrentSelectionContextMenu=5, ...
            switch (raw)
            {
                case 0: return "None";
                case 1: return "AddIn";
                case 2: return "Import";
                case 3: return "Export";
                case 4: return "Help";
                case 5: return "CurrentSelectionContextMenu";
                case 6: return "CurrentSelection2DContextMenu";
                default: return raw.ToString();
            }
        }
    }
}
