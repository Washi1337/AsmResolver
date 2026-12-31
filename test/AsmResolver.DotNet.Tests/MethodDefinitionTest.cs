using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using AsmResolver.DotNet.Builder;
using AsmResolver.DotNet.Code.Cil;
using AsmResolver.DotNet.Serialized;
using AsmResolver.DotNet.Signatures;
using AsmResolver.DotNet.TestCases.Events;
using AsmResolver.DotNet.TestCases.Generics;
using AsmResolver.DotNet.TestCases.Methods;
using AsmResolver.DotNet.TestCases.NestedClasses;
using AsmResolver.DotNet.TestCases.Properties;
using AsmResolver.PE;
using AsmResolver.PE.Builder;
using AsmResolver.PE.DotNet;
using AsmResolver.PE.DotNet.Cil;
using AsmResolver.PE.DotNet.Metadata;
using AsmResolver.PE.DotNet.Metadata.Tables;
using AsmResolver.PE.DotNet.VTableFixups;
using AsmResolver.PE.File;
using AsmResolver.Tests.Runners;
using Xunit;

namespace AsmResolver.DotNet.Tests
{
    public class MethodDefinitionTest: IClassFixture<TemporaryDirectoryFixture>
    {
        private const string NonWindowsPlatform = "Test operates on native Windows binaries.";

        private readonly TemporaryDirectoryFixture _fixture;

        public MethodDefinitionTest(TemporaryDirectoryFixture fixture)
        {
            _fixture = fixture;
        }

        private static MethodDefinition RebuildAndLookup(MethodDefinition method)
        {
            var stream = new MemoryStream();
            method.DeclaringModule!.Write(stream);

            var newModule = ModuleDefinition.FromBytes(stream.ToArray(), TestReaderParameters);
            return newModule
                .TopLevelTypes.First(t => t.FullName == method.DeclaringType!.FullName)
                .Methods.First(f => f.Name == method.Name);
        }

        [Fact]
        public void ReadName()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleMethod).Assembly.Location, TestReaderParameters);
            var type = module.TopLevelTypes.First(t => t.Name == nameof(SingleMethod));
            var method = type.Methods.FirstOrDefault(m => m.Name == nameof(SingleMethod.VoidParameterlessMethod));
            Assert.NotNull(method);
        }

        [Theory]
        [InlineData(".ctor", "System.Void")]
        [InlineData(nameof(MultipleMethods.VoidParameterlessMethod), "System.Void")]
        [InlineData(nameof(MultipleMethods.IntParameterlessMethod), "System.Int32")]
        [InlineData(nameof(MultipleMethods.TypeDefOrRefParameterlessMethod), "AsmResolver.DotNet.TestCases.Methods.MultipleMethods")]
        public void ReadReturnType(string methodName, string expectedReturnType)
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var type = module.TopLevelTypes.First(t => t.Name == nameof(MultipleMethods));
            var method = type.Methods.First(m => m.Name == methodName);
            Assert.Equal(expectedReturnType, method.Signature!.ReturnType.FullName);
        }

        [Fact]
        public void ReadDeclaringType()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleMethod).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(SingleMethod).GetMethod(nameof(SingleMethod.VoidParameterlessMethod))!.MetadataToken);
            Assert.NotNull(method.DeclaringType);
            Assert.Equal(nameof(SingleMethod), method.DeclaringType.Name);
        }

        [Fact]
        public void ReadEmptyParameterDefinitions()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.VoidParameterlessMethod))!.MetadataToken);
            Assert.Empty(method.ParameterDefinitions);
        }

        [Fact]
        public void ReadSingleParameterDefinition()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.SingleParameterMethod))!.MetadataToken);
            Assert.Single(method.ParameterDefinitions);
        }

        [Fact]
        public void ReadMultipleParameterDefinitions()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.MultipleParameterMethod))!.MetadataToken);
            Assert.Equal(3, method.ParameterDefinitions.Count);
        }

        [Fact]
        public void MaliciouslyReusedParameterListShouldOnlyBeAddedOnce()
        {
            // Prepare module with some types and methods.
            var assembly = new AssemblyDefinition("Foo", new Version(1, 0, 0, 0));
            var module = new ModuleDefinition("Foo.dll");
            module.FileCharacteristics |= Characteristics.Dll;
            assembly.Modules.Add(module);

            var type = module.GetOrCreateModuleType();
            var signature = MethodSignature.CreateStatic(module.CorLibTypeFactory.Void, [module.CorLibTypeFactory.Int32, module.CorLibTypeFactory.Int32]);
            var method1 = new MethodDefinition("Method", MethodAttributes.Static, signature);
            method1.ParameterDefinitions.Add(new ParameterDefinition("param1"));
            method1.ParameterDefinitions.Add(new ParameterDefinition("param2"));
            type.Methods.Add(method1);

            var method2 = new MethodDefinition("Method2", MethodAttributes.Static, signature);
            type.Methods.Add(method2);

            var method3 = new MethodDefinition("Method2", MethodAttributes.Static, signature);
            type.Methods.Add(method3);

            var method4 = new MethodDefinition("Method2", MethodAttributes.Static, signature);
            type.Methods.Add(method4);

            // Lower to a PE image.
            var result = new ManagedPEImageBuilder().CreateImage(module);
            var image = result.ConstructedImage!;
            var method1Token = result.TokenMapping[method1];
            var method2Token = result.TokenMapping[method2];
            var method3Token = result.TokenMapping[method3];
            var method4Token = result.TokenMapping[method4];

            // Make type 3 reuse the field list of type 1.
            var stream = image.DotNetDirectory!.Metadata!.GetStream<TablesStream>();
            var methodTable = stream.GetTable<MethodDefinitionRow>(TableIndex.Method);

            ref var method3Row = ref methodTable.GetRowRef(method3Token.Rid);
            method3Row.ParameterList = methodTable.GetByRid(method1Token.Rid).ParameterList;
            ref var method4Row = ref methodTable.GetRowRef(method4Token.Rid);
            method4Row.ParameterList = methodTable.GetByRid(method2Token.Rid).ParameterList;

            // Verify.
            var bag = new DiagnosticBag();
            var newModule = ModuleDefinition.FromImage(image, new ModuleReaderParameters(bag));
            Assert.Equal(2, newModule.LookupMember<MethodDefinition>(method1Token).ParameterDefinitions.Count);
            Assert.Empty(newModule.LookupMember<MethodDefinition>(method3Token).ParameterDefinitions);
        }

        [Fact]
        public void ReadEmptyParametersStatic()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.VoidParameterlessMethod))!.MetadataToken);
            Assert.Empty(method.Parameters);
        }

        [Fact]
        public void ReadSingleParameterStatic()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.SingleParameterMethod))!.MetadataToken);
            Assert.Single(method.Parameters);
            Assert.Equal("intParameter", method.Parameters[0].Name);
            Assert.True(method.Parameters[0].ParameterType.IsTypeOf("System", "Int32"));
        }

        [Fact]
        public void ReadMultipleParameterStatic()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.MultipleParameterMethod))!.MetadataToken);
            Assert.Equal(3, method.Parameters.Count);

            Assert.Equal("intParameter", method.Parameters[0].Name);
            Assert.True(method.Parameters[0].ParameterType.IsTypeOf("System", "Int32"),
                "Expected first parameter to be of type System.Int32.");

            Assert.Equal("stringParameter", method.Parameters[1].Name);
            Assert.True(method.Parameters[1].ParameterType.IsTypeOf("System", "String"),
                "Expected second parameter to be of type System.String.");

            Assert.Equal("typeDefOrRefParameter", method.Parameters[2].Name);
            Assert.True(method.Parameters[2].ParameterType.IsTypeOf("AsmResolver.DotNet.TestCases.Methods", "MultipleMethods"),
                "Expected third parameter to be of type AsmResolver.TestCases.DotNet.MultipleMethods.");
        }

        [Fact]
        public void ReadParameterlessInt32MethodFullName()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.IntParameterlessMethod))!.MetadataToken);

            Assert.Equal(
                "System.Int32 AsmResolver.DotNet.TestCases.Methods.MultipleMethods::IntParameterlessMethod()",
                method.FullName);
        }

        [Fact]
        public void ReadParameterlessMethodFullName()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.VoidParameterlessMethod))!.MetadataToken);

            Assert.Equal(
                "System.Void AsmResolver.DotNet.TestCases.Methods.MultipleMethods::VoidParameterlessMethod()",
                method.FullName);
        }

        [Fact]
        public void ReadSingleParameterMethodFullName()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.SingleParameterMethod))!.MetadataToken);

            Assert.Equal(
                "System.Void AsmResolver.DotNet.TestCases.Methods.MultipleMethods::SingleParameterMethod(System.Int32)",
                method.FullName);
        }

        [Fact]
        public void ReadMultipleParametersMethodFullName()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.MultipleParameterMethod))!.MetadataToken);

            Assert.Equal(
                "System.Void AsmResolver.DotNet.TestCases.Methods.MultipleMethods::MultipleParameterMethod(System.Int32, System.String, AsmResolver.DotNet.TestCases.Methods.MultipleMethods)",
                method.FullName);
        }

        [Fact]
        public void ReadNormalMethod()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleMethod).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(SingleMethod).GetMethod(nameof(SingleMethod.VoidParameterlessMethod))!.MetadataToken);

            Assert.False(method.IsGetMethod);
            Assert.False(method.IsSetMethod);
            Assert.False(method.IsAddMethod);
            Assert.False(method.IsRemoveMethod);
            Assert.False(method.IsFireMethod);
        }

        [Fact]
        public void ReadIsGetMethod()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleProperty).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(SingleProperty).GetMethod("get_" + nameof(SingleProperty.IntProperty))!.MetadataToken);

            Assert.True(method.IsGetMethod);
        }

        [Fact]
        public void ReadIsSetMethod()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleProperty).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(SingleProperty).GetMethod("set_" + nameof(SingleProperty.IntProperty))!.MetadataToken);

            Assert.True(method.IsSetMethod);
        }

        [Fact]
        public void ReadIsAddMethod()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleEvent).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(SingleEvent).GetMethod("add_" + nameof(SingleEvent.SimpleEvent))!.MetadataToken);

            Assert.True(method.IsAddMethod);
        }

        [Fact]
        public void ReadIsRemoveMethod()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleEvent).Assembly.Location, TestReaderParameters);
            var method = (MethodDefinition) module.LookupMember(
                typeof(SingleEvent).GetMethod("remove_" + nameof(SingleEvent.SimpleEvent))!.MetadataToken);

            Assert.True(method.IsRemoveMethod);
        }

        [Fact]
        public void ReadSignatureIsReturnsValue()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = module.TopLevelTypes
                .First(t => t.Name == nameof(MultipleMethods)).Methods
                .First(m => m.Name == nameof(MultipleMethods.IntParameterlessMethod));
            Assert.True(method.Signature!.ReturnsValue);
        }

        [Fact]
        public void ReadSignatureNotReturnsValue()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method = module.TopLevelTypes
                .First(t => t.Name == nameof(MultipleMethods)).Methods
                .First(m => m.Name == nameof(MultipleMethods.VoidParameterlessMethod));
            Assert.False(method.Signature!.ReturnsValue);
        }

        private static AssemblyDefinition CreateDummyLibraryWithExport(int methodCount, bool is32Bit)
        {
            // Build new dummy lib.
            var assembly = new AssemblyDefinition("MyLibrary", new Version(1, 0, 0, 0));
            var module = new ModuleDefinition("MyLibrary.dll");
            module.Attributes &= ~DotNetDirectoryFlags.ILOnly;

            if (is32Bit)
            {
                module.Attributes |= DotNetDirectoryFlags.Bit32Required;
                module.FileCharacteristics |= Characteristics.Dll | Characteristics.Machine32Bit;
                module.PEKind = OptionalHeaderMagic.PE32;
                module.MachineType = MachineType.I386;
            }
            else
            {
                module.FileCharacteristics |= Characteristics.Dll;
                module.PEKind = OptionalHeaderMagic.PE32Plus;
                module.MachineType = MachineType.Amd64;
            }

            assembly.Modules.Add(module);

            // Import Console.WriteLine.
            var writeLine = module.CorLibTypeFactory.CorLibScope
                .CreateTypeReference("System", "Console")
                .CreateMemberReference(
                    "WriteLine",
                    MethodSignature.CreateStatic(module.CorLibTypeFactory.Void, [module.CorLibTypeFactory.String])
                );

            // Add a couple unmanaged exports.
            for (int i = 0; i < methodCount; i++)
                AddExportedMethod($"MyMethod{i.ToString()}");

            return assembly;

            void AddExportedMethod(string methodName)
            {
                // New static method.
                var method = new MethodDefinition(
                    methodName,
                    MethodAttributes.Public | MethodAttributes.Static,
                    MethodSignature.CreateStatic(module.CorLibTypeFactory.Void));

                // Add a Console.WriteLine call
                var body = new CilMethodBody();
                method.MethodBody = body;
                body.Instructions.Add(CilOpCodes.Ldstr, $"Hello from {methodName}.");
                body.Instructions.Add(CilOpCodes.Call, writeLine);
                body.Instructions.Add(CilOpCodes.Ret);

                // Add to <Module>
                module.GetOrCreateModuleType().Methods.Add(method);

                // Register as unmanaged export.
                method.ExportInfo = new UnmanagedExportInfo(methodName,
                    is32Bit ? VTableType.VTable32Bit : VTableType.VTable64Bit);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReadExportMethodByName(bool is32Bit)
        {
            byte[] binary = is32Bit
                ? Properties.Resources.MyLibrary_X86
                : Properties.Resources.MyLibrary_X64;

            var module = ModuleDefinition.FromBytes(binary, TestReaderParameters);

            const int methodCount = 3;

            int matchedMethods = 0;
            foreach (var method in module.GetOrCreateModuleType().Methods)
            {
                if (method.Name!.Value.StartsWith("MyMethod"))
                {
                    Assert.True(method.ExportInfo.HasValue);
                    Assert.Equal(method.Name, method.ExportInfo.Value.Name);
                    matchedMethods++;
                }
            }

            Assert.Equal(methodCount, matchedMethods);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void PersistExportMethodByName(bool is32Bit)
        {
            Assert.SkipUnless(RuntimeInformation.IsOSPlatform(OSPlatform.Windows), NonWindowsPlatform);

            const int methodCount = 3;

            var assembly = CreateDummyLibraryWithExport(methodCount, is32Bit);
            var runner = _fixture.GetRunner<NativePERunner>();

            string suffix = is32Bit ? "x86" : "x64";

            // Write library to temp dir.
            string libraryPath = Path.ChangeExtension(runner.GetTestExecutablePath(
                nameof(MethodDefinitionTest),
                nameof(PersistExportMethodByName),
                $"MyLibrary.{suffix}.dll"), ".dll");
            assembly.Write(libraryPath);

            // Write caller to temp dir.
            string callerPath = runner.GetTestExecutablePath(
                nameof(MethodDefinitionTest),
                nameof(PersistExportMethodByName),
                $"CallManagedExport.{suffix}.exe");
            File.WriteAllBytes(callerPath, is32Bit
                ? Properties.Resources.CallManagedExport_X86
                : Properties.Resources.CallManagedExport_X64);

            // Verify all exported methods.
            for (int i = 0; i < methodCount; i++)
            {
                string methodName = $"MyMethod{i.ToString()}";
                string output = runner.RunAndCaptureOutput(callerPath, new[]
                {
                    libraryPath,
                    methodName
                });
                Assert.Contains($"Hello from {methodName}.", output);
            }
        }

        [Fact]
        public void SingleExportWithOrdinalShouldUpdateBaseOrdinal()
        {
            const uint ordinal = 100u;

            var module = CreateDummyLibraryWithExport(1, false).ManifestModule!;

            var method = module.GetModuleType()!.Methods.First(m => m.Name == "MyMethod0");
            method.ExportInfo = new UnmanagedExportInfo(ordinal, "MyMethod0", VTableType.VTable32Bit);

            var image = module.ToPEImage();
            Assert.NotNull(image.Exports);
            var entry = Assert.Single(image.Exports.Entries);
            Assert.Equal(ordinal, entry.Ordinal);
            Assert.Equal(ordinal, image.Exports.BaseOrdinal);
        }

        [Theory]
        [InlineData(new[] {0, 1, 2})]
        [InlineData(new[] {2, 1, 0})]
        [InlineData(new[] {1, 0, 2})]
        public void MultipleExportsWithFixedOrdinalInSequenceShouldUpdateBaseOrdinal(int[] order)
        {
            string[] names =
            {
                "MyMethod0",
                "MyMethod1",
                "MyMethod2",
            };
            const uint baseOrdinal = 100u;

            var module = CreateDummyLibraryWithExport(3, false).ManifestModule!;

            var methods = module.GetModuleType()!.Methods;
            var method1 = methods.First(m => m.Name == names[order[0]]);
            var method2 = methods.First(m => m.Name == names[order[1]]);
            var method3 = methods.First(m => m.Name == names[order[2]]);
            method1.ExportInfo = new UnmanagedExportInfo(baseOrdinal, names[order[0]], VTableType.VTable32Bit);
            method2.ExportInfo = new UnmanagedExportInfo(baseOrdinal + 1, names[order[1]], VTableType.VTable32Bit);
            method3.ExportInfo = new UnmanagedExportInfo(baseOrdinal + 2, names[order[2]], VTableType.VTable32Bit);

            var image = module.ToPEImage();
            Assert.NotNull(image.Exports);
            Assert.Equal(3, image.Exports.Entries.Count);
            Assert.Equal(baseOrdinal, image.Exports.Entries[0].Ordinal);
            Assert.Equal(names[order[0]], image.Exports.Entries[0].Name);
            Assert.Equal(baseOrdinal + 1, image.Exports.Entries[1].Ordinal);
            Assert.Equal(names[order[1]], image.Exports.Entries[1].Name);
            Assert.Equal(baseOrdinal + 2, image.Exports.Entries[2].Ordinal);
            Assert.Equal(names[order[2]], image.Exports.Entries[2].Name);
            Assert.Equal(baseOrdinal, image.Exports.BaseOrdinal);
        }

        [Fact]
        public void PreferInsertingFloatingExportsBeforeFixedExports()
        {
            const uint ordinal = 100u;

            var module = CreateDummyLibraryWithExport(2, false).ManifestModule!;

            var methods = module.GetModuleType()!.Methods;
            var method1 = methods.First(m => m.Name == "MyMethod0");
            var method2 = methods.First(m => m.Name == "MyMethod1");
            method1.ExportInfo = new UnmanagedExportInfo(ordinal, "MyMethod0", VTableType.VTable32Bit);
            method2.ExportInfo = new UnmanagedExportInfo("MyMethod1", VTableType.VTable32Bit);

            var image = module.ToPEImage();
            Assert.NotNull(image.Exports);
            Assert.Equal(2, image.Exports.Entries.Count);
            Assert.Equal("MyMethod1", image.Exports.Entries[0].Name);
            Assert.Equal("MyMethod0", image.Exports.Entries[1].Name);
            Assert.Equal(ordinal - 1, image.Exports.BaseOrdinal);
        }

        [Fact]
        public void AppendFloatingExportsToEndIfNoSpaceBeforeFixedExports()
        {
            const uint ordinal = 2u;

            var module = CreateDummyLibraryWithExport(4, false).ManifestModule!;

            var methods = module.GetModuleType()!.Methods;
            var method1 = methods.First(m => m.Name == "MyMethod0");
            var method2 = methods.First(m => m.Name == "MyMethod1");
            var method3 = methods.First(m => m.Name == "MyMethod2");
            var method4 = methods.First(m => m.Name == "MyMethod3");
            method1.ExportInfo = new UnmanagedExportInfo(ordinal, "MyMethod0", VTableType.VTable32Bit);
            method2.ExportInfo = new UnmanagedExportInfo("MyMethod1", VTableType.VTable32Bit);
            method3.ExportInfo = new UnmanagedExportInfo("MyMethod2", VTableType.VTable32Bit);
            method4.ExportInfo = new UnmanagedExportInfo("MyMethod3", VTableType.VTable32Bit);

            var image = module.ToPEImage();
            Assert.NotNull(image.Exports);
            Assert.Equal(4, image.Exports.Entries.Count);
            Assert.Equal("MyMethod0", image.Exports.Entries[1].Name);
            Assert.Equal(1u, image.Exports.BaseOrdinal);
        }

        [Fact]
        public void PreferInsertingFloatingExportsInGapsBetweenFixedExports()
        {
            const uint ordinal1 = 1u;
            const uint ordinal2 = 3u;

            var module = CreateDummyLibraryWithExport(3, false).ManifestModule!;

            var methods = module.GetModuleType()!.Methods;
            var method1 = methods.First(m => m.Name == "MyMethod0");
            var method2 = methods.First(m => m.Name == "MyMethod1");
            var method3 = methods.First(m => m.Name == "MyMethod2");
            method1.ExportInfo = new UnmanagedExportInfo(ordinal1, "MyMethod0", VTableType.VTable32Bit);
            method2.ExportInfo = new UnmanagedExportInfo(ordinal2, "MyMethod1", VTableType.VTable32Bit);
            method3.ExportInfo = new UnmanagedExportInfo( "MyMethod2", VTableType.VTable32Bit);

            var image = module.ToPEImage();
            Assert.NotNull(image.Exports);
            Assert.Equal("MyMethod0", image.Exports.Entries[0].Name);
            Assert.Equal("MyMethod2", image.Exports.Entries[1].Name);
            Assert.Equal("MyMethod1", image.Exports.Entries[2].Name);
            Assert.Equal(ordinal1, image.Exports.BaseOrdinal);
        }

        [Fact]
        public void FillUpExportGapsWithDummyExports()
        {
            const uint ordinal1 = 25u;
            const uint ordinal2 = 50u;
            const uint ordinal3 = 75u;

            var module = CreateDummyLibraryWithExport(3, false).ManifestModule!;

            var methods = module.GetModuleType()!.Methods;
            var method1 = methods.First(m => m.Name == "MyMethod0");
            var method2 = methods.First(m => m.Name == "MyMethod1");
            var method3 = methods.First(m => m.Name == "MyMethod2");
            method1.ExportInfo = new UnmanagedExportInfo(ordinal1, "MyMethod0", VTableType.VTable32Bit);
            method2.ExportInfo = new UnmanagedExportInfo(ordinal2, "MyMethod1", VTableType.VTable32Bit);
            method3.ExportInfo = new UnmanagedExportInfo(ordinal3, "MyMethod2", VTableType.VTable32Bit);

            var image = module.ToPEImage();
            Assert.NotNull(image.Exports);
            Assert.Equal(51, image.Exports.Entries.Count);

            foreach (var entry in image.Exports.Entries)
            {
                switch (entry.Ordinal)
                {
                    case ordinal1:
                        Assert.Equal("MyMethod0", entry.Name);
                        Assert.NotNull(entry.Address.GetSegment());
                        break;
                    case ordinal2:
                        Assert.Equal("MyMethod1", entry.Name);
                        Assert.NotNull(entry.Address.GetSegment());
                        break;
                    case ordinal3:
                        Assert.Equal("MyMethod2", entry.Name);
                        Assert.NotNull(entry.Address.GetSegment());
                        break;
                    default:
                        Assert.False(entry.IsByName);
                        Assert.Null(entry.Address.GetSegment());
                        break;
                }
            }

            Assert.Equal(ordinal1, image.Exports.BaseOrdinal);
        }

        [Fact]
        public void UnorderedOrdinalNamePointerTableIsSortedByBuilder()
        {
            // https://github.com/Washi1337/AsmResolver/issues/792

            var module = CreateDummyLibraryWithExport(3, false).ManifestModule!;

            var methods = module.GetModuleType()!.Methods;
            var method1 = methods.First(m => m.Name == "MyMethod0");
            var method2 = methods.First(m => m.Name == "MyMethod1");
            var method3 = methods.First(m => m.Name == "MyMethod2");

            // Create unsorted array of exports.
            method1.ExportInfo = new UnmanagedExportInfo("BBBB", VTableType.VTable32Bit | VTableType.VTableFromUnmanaged);
            method2.ExportInfo = new UnmanagedExportInfo("AAAA", VTableType.VTable32Bit | VTableType.VTableFromUnmanaged);
            method3.ExportInfo = new UnmanagedExportInfo("CCCC", VTableType.VTable32Bit | VTableType.VTableFromUnmanaged);

            // Build
            var runner = _fixture.GetRunner<NativePERunner>();
            string path = runner.Rebuild(module.ToPEImage().ToPEFile(new ManagedPEFileBuilder()), "Test.dll");

            // Verify name table is sorted but function table is not.
            var image = PEImage.FromFile(path);
            Assert.NotNull(image.Exports);
            Assert.Equal(["AAAA", "BBBB", "CCCC"], image.Exports.OriginalOrdinalNameTable.Select(x => x.Name));
            Assert.Equal(["BBBB", "AAAA", "CCCC"], image.Exports.Entries.Select(x => x.Name));

            // Verify native PE loader accepts the functions:
            string getProcAddress = runner.GetTestExecutablePath("GetProcAddress.exe");
            File.WriteAllBytes(getProcAddress, TemporaryDirectoryFixture.GetProcAddressHelper);

            Assert.Contains("Test+0x", runner.RunAndCaptureOutput(getProcAddress, [path, "AAAA"]));
            Assert.Contains("Test+0x", runner.RunAndCaptureOutput(getProcAddress, [path, "BBBB"]));
            Assert.Contains("Test+0x", runner.RunAndCaptureOutput(getProcAddress, [path, "CCCC"]));
        }

        [Theory]
        [InlineData("NonGenericMethodInNonGenericType",
            "System.Void AsmResolver.DotNet.TestCases.Generics.NonGenericType::NonGenericMethodInNonGenericType()")]
        [InlineData("GenericMethodInNonGenericType",
            "System.Void AsmResolver.DotNet.TestCases.Generics.NonGenericType::GenericMethodInNonGenericType<U1, U2, U3>()")]
        [InlineData("GenericMethodWithConstraints",
            "System.Void AsmResolver.DotNet.TestCases.Generics.NonGenericType::GenericMethodWithConstraints<T1, T2>()")]
        public void MethodFullNameTests(string methodName, string expectedFullName)
        {
            var module = ModuleDefinition.FromFile(typeof(NonGenericType).Assembly.Location, TestReaderParameters);
            var method = module
                .TopLevelTypes.First(t => t.Name == nameof(NonGenericType))
                .Methods.First(m => m.Name == methodName);

            Assert.Equal(expectedFullName, method.FullName);
        }

        [Fact]
        public void VerifyStaticShouldHaveHasThisUnsetOnConstruction()
        {
            var module = new ModuleDefinition("Module");
            var factory = module.CorLibTypeFactory;

            _ = new MethodDefinition("Static", MethodAttributes.Static, MethodSignature.CreateStatic(factory.Void));

            Assert.ThrowsAny<ArgumentException>(() => new MethodDefinition(
                "StaticWithHasThis",
                MethodAttributes.Static,
                MethodSignature.CreateInstance(factory.Void)
            ));

            Assert.ThrowsAny<ArgumentException>(() => new MethodDefinition(
                "InstanceWithNoHasThis",
                MethodAttributes.Private,
                MethodSignature.CreateStatic(factory.Void)
            ));
        }

        [Fact]
        public void VerifyStaticShouldHaveHasThisUnsetOnExplicitVerify()
        {
            var module = new ModuleDefinition("Module");
            var factory = module.CorLibTypeFactory;

            var method = new MethodDefinition("Method", MethodAttributes.Static, MethodSignature.CreateStatic(factory.Void));
            method.VerifyMetadata(module.RuntimeContext);

            method.IsStatic = false;
            method.Signature!.HasThis = false;
            Assert.ThrowsAny<AggregateException>(() => method.VerifyMetadata(module.RuntimeContext));

            method.IsStatic = true;
            method.Signature!.HasThis = true;
            Assert.ThrowsAny<AggregateException>(() => method.VerifyMetadata(module.RuntimeContext));
        }

        [Fact]
        public void VerifyGenericParameterCount()
        {
            var module = new ModuleDefinition("Module");
            var factory = module.CorLibTypeFactory;

            var method = new MethodDefinition("Method", MethodAttributes.Static, MethodSignature.CreateStatic(factory.Void));
            method.VerifyMetadata(module.RuntimeContext);

            method.GenericParameters.Add(new GenericParameter("T1"));
            method.GenericParameters.Add(new GenericParameter("T2"));

            Assert.ThrowsAny<AggregateException>(() => method.VerifyMetadata(module.RuntimeContext));

            method.Signature!.IsGeneric = true;
            method.Signature!.GenericParameterCount = 2;

            method.VerifyMetadata(module.RuntimeContext);
        }

        [Fact]
        public void CreateParameterlessConstructorFromModuleDefinition()
        {
            var module = ModuleDefinition.FromFile(typeof(Constructors).Assembly.Location, TestReaderParameters);
            var ctor = MethodDefinition.CreateConstructor(module);

            Assert.True(ctor.IsConstructor);
            Assert.Empty(ctor.Parameters);
            Assert.NotNull(ctor.CilMethodBody);
            Assert.Equal(CilOpCodes.Ret, Assert.Single(ctor.CilMethodBody.Instructions).OpCode);
        }

        [Fact]
        public void CreateConstructorFromModuleDefinition()
        {
            var module = ModuleDefinition.FromFile(typeof(Constructors).Assembly.Location, TestReaderParameters);
            var factory = module.CorLibTypeFactory;
            var ctor = MethodDefinition.CreateConstructor(module, [factory.Int32, factory.Double]);

            Assert.True(ctor.IsConstructor);
            Assert.Equal(new[] {factory.Int32, factory.Double}, ctor.Parameters.Select(x => x.ParameterType));
        }

        [Fact]
        public void CreateParameterlessConstructorFromCorLibTypeFactory()
        {
            var module = ModuleDefinition.FromFile(typeof(Constructors).Assembly.Location, TestReaderParameters);
            var ctor = MethodDefinition.CreateConstructor(module.CorLibTypeFactory);

            Assert.True(ctor.IsConstructor);
            Assert.Empty(ctor.Parameters);
            Assert.NotNull(ctor.CilMethodBody);
            Assert.Equal(CilOpCodes.Ret, Assert.Single(ctor.CilMethodBody.Instructions).OpCode);
        }

        [Fact]
        public void CreateConstructorFromCorLibTypeFactory()
        {
            var module = ModuleDefinition.FromFile(typeof(Constructors).Assembly.Location, TestReaderParameters);
            var factory = module.CorLibTypeFactory;
            var ctor = MethodDefinition.CreateConstructor(factory, [factory.Int32, factory.Double]);

            Assert.True(ctor.IsConstructor);
            Assert.Equal(new[] { factory.Int32, factory.Double }, ctor.Parameters.Select(x => x.ParameterType));
        }

        [Fact]
        public void BodyHasOwner()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleMethod).Assembly.Location, TestReaderParameters);
            var method = module.LookupMember<MethodDefinition>(
                typeof(SingleMethod).GetMethod(nameof(SingleMethod.VoidParameterlessMethod))!.MetadataToken
            );

            var body = method.MethodBody;
            Assert.NotNull(body);
            Assert.Same(method, body.Owner);
        }

        [Fact]
        public void RemovingBodyShouldClearOwner()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleMethod).Assembly.Location, TestReaderParameters);
            var method = module.LookupMember<MethodDefinition>(
                typeof(SingleMethod).GetMethod(nameof(SingleMethod.VoidParameterlessMethod))!.MetadataToken
            );

            var body = method.MethodBody!;
            Assert.Same(method, body.Owner);
            method.MethodBody = null;
            Assert.Null(body.Owner);
        }

        [Fact]
        public void AssigningNewBodyShouldUpdateOwner()
        {
            var module = ModuleDefinition.FromFile(typeof(SingleMethod).Assembly.Location, TestReaderParameters);
            var method = module.LookupMember<MethodDefinition>(
                typeof(SingleMethod).GetMethod(nameof(SingleMethod.VoidParameterlessMethod))!.MetadataToken
            );

            var originalBody = method.MethodBody!;
            var newBody = new CilMethodBody();

            Assert.Same(method, originalBody.Owner);
            Assert.Null(newBody.Owner);

            method.MethodBody = newBody;

            Assert.Null(originalBody.Owner);
            Assert.Same(method, newBody.Owner);
        }

        [Fact]
        public void AssignBodyOfOtherMethodShouldThrow()
        {
            var module = ModuleDefinition.FromFile(typeof(MultipleMethods).Assembly.Location, TestReaderParameters);
            var method1 = module.LookupMember<MethodDefinition>(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.VoidParameterlessMethod))!.MetadataToken
            );
            var method2 = module.LookupMember<MethodDefinition>(
                typeof(MultipleMethods).GetMethod(nameof(MultipleMethods.IntParameterlessMethod))!.MetadataToken
            );

            Assert.ThrowsAny<ArgumentException>(() => method1.MethodBody = method2.MethodBody);
        }

        [Fact]
        public void VerifyAsyncMethodSignature()
        {
            var context = new RuntimeContext(DotNetRuntimeInfo.NetCoreApp(10, 0));
            var module = new ModuleDefinition("Module", context.TargetRuntime);

            var factory = module.CorLibTypeFactory;

            var method = new MethodDefinition("Method", MethodAttributes.Static, MethodSignature.CreateStatic(factory.Void))
            {
                IsRuntimeAsync = true
            };
            module.GetOrCreateModuleType().Methods.Add(method);
            Assert.NotNull(method.Signature);

            method.VerifyMetadata(module.RuntimeContext);

            method.IsSynchronized = true;
            Assert.Throws<AggregateException>(() => method.VerifyMetadata(module.RuntimeContext));
            method.IsSynchronized = false;

            method.Signature.Attributes |= CallingConventionAttributes.VarArg;
            Assert.Throws<AggregateException>(() => method.VerifyMetadata(module.RuntimeContext));
            method.Signature.Attributes &= ~CallingConventionAttributes.VarArg;

            method.Signature.ReturnType = factory.Int32.MakeByReferenceType();
            Assert.Throws<AggregateException>(() => method.VerifyMetadata(module.RuntimeContext));

            method.Signature.ReturnType = factory.CorLibScope
                .CreateTypeReference("System", "Span`1")
                .MakeGenericInstanceType(isValueType: true, [factory.Int32]);

            Assert.Throws<AggregateException>(() => method.VerifyMetadata(context));
        }

        [Fact]
        public void ExternalTypeDefAsReturnTypeShouldAutoConvertToTypeRef()
        {
            var sourceModule = ModuleDefinition.FromFile(typeof(TopLevelClass1).Assembly.Location, TestReaderParameters);
            var sourceType = sourceModule.LookupMember<TypeDefinition>(typeof(TopLevelClass1).MetadataToken);

            var targetModule = ModuleDefinition.FromBytes(Properties.Resources.HelloWorld, TestReaderParameters);
            var method = new MethodDefinition("Method", MethodAttributes.Static, MethodSignature.CreateStatic(sourceType.ToTypeSignature()));
            targetModule.GetOrCreateModuleType().Methods.Add(method);

            var newMethod = RebuildAndLookup(method);

            var newType = Assert.IsAssignableFrom<TypeReference>(newMethod.Signature?.ReturnType.GetUnderlyingTypeDefOrRef());
            Assert.Equal<ITypeDefOrRef>(sourceType, newType, SignatureComparer.Default);
        }

        [Fact]
        public void ExternalTypeDefAsParameterTypeShouldAutoConvertToTypeRef()
        {
            var sourceModule = ModuleDefinition.FromFile(typeof(TopLevelClass1).Assembly.Location, TestReaderParameters);
            var sourceType = sourceModule.LookupMember<TypeDefinition>(typeof(TopLevelClass1).MetadataToken);

            var targetModule = ModuleDefinition.FromBytes(Properties.Resources.HelloWorld, TestReaderParameters);
            var method = new MethodDefinition("Method", MethodAttributes.Static,
                MethodSignature.CreateStatic(targetModule.CorLibTypeFactory.Void, [sourceType.ToTypeSignature()])
            );
            targetModule.GetOrCreateModuleType().Methods.Add(method);

            var newMethod = RebuildAndLookup(method);

            var newType = Assert.IsAssignableFrom<TypeReference>(newMethod.Signature?.ParameterTypes[0].GetUnderlyingTypeDefOrRef());
            Assert.Equal<ITypeDefOrRef>(sourceType, newType, SignatureComparer.Default);
        }
    }
}
