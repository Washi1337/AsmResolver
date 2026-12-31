using System;
using System.IO;
using AsmResolver.DotNet.Builder;
using AsmResolver.DotNet.Signatures;
using AsmResolver.PE;
using AsmResolver.PE.DotNet.Metadata.Tables;
using Xunit;

namespace AsmResolver.DotNet.Tests;

public class TargetRuntimeProberTest
{
    [Fact]
    public void DetectTargetNetFramework40()
    {
        var image = PEImage.FromBytes(Properties.Resources.HelloWorld, TestReaderParameters.PEReaderParameters);

        Assert.True(TargetRuntimeProber.TryGetLikelyTargetRuntime(image, out var targetRuntime));
        Assert.True(targetRuntime.IsNetFramework);
        Assert.Contains(DotNetRuntimeInfo.NetFrameworkName, targetRuntime.Name);
        Assert.Equal(4, targetRuntime.Version.Major);
        Assert.Equal(0, targetRuntime.Version.Minor);
    }

    [Fact]
    public void DetectTargetNetCore()
    {
        var image = PEImage.FromBytes(Properties.Resources.HelloWorld_NetCore, TestReaderParameters.PEReaderParameters);

        Assert.True(TargetRuntimeProber.TryGetLikelyTargetRuntime(image, out var targetRuntime));
        Assert.True(targetRuntime.IsNetCoreApp);
        Assert.Contains(DotNetRuntimeInfo.NetCoreAppName, targetRuntime.Name);
        Assert.Equal(2, targetRuntime.Version.Major);
        Assert.Equal(2, targetRuntime.Version.Minor);
    }

    [Fact]
    public void DetectTargetSilverlight5()
    {
        var image = PEImage.FromBytes(
            Properties.Resources.HelloWorld_Silverlight5,
            TestReaderParameters.PEReaderParameters
        );

        Assert.True(TargetRuntimeProber.TryGetLikelyTargetRuntime(image, out var targetRuntime));
        Assert.Equal(DotNetRuntimeInfo.Silverlight(5, 0), targetRuntime);
    }

    [Fact]
    public void DetectTargetStandard()
    {
        var image = PEImage.FromFile(typeof(TestCases.Types.Class).Assembly.Location, TestReaderParameters.PEReaderParameters);

        Assert.True(TargetRuntimeProber.TryGetLikelyTargetRuntime(image, out var targetRuntime));
        Assert.True(targetRuntime.IsNetStandard);
        Assert.Contains(DotNetRuntimeInfo.NetStandardName, targetRuntime.Name);
        Assert.Equal(2, targetRuntime.Version.Major);
    }

    [Fact]
    public void IgnoreUnsupportedCorLibReference()
    {
        // https://github.com/Washi1337/AsmResolver/issues/790

        var assembly = new AssemblyDefinition("TestAssembly", new Version(1, 0, 0, 0));
        var module = new ModuleDefinition("TestAssembly.dll", KnownCorLibs.MsCorLib_v4_0_0_0);
        assembly.Modules.Add(module);
        var invalidCorLib = new AssemblyReference(
            "mscorlib",
            new Version(ushort.MaxValue, ushort.MaxValue, ushort.MaxValue, ushort.MaxValue)
        );
        module.GetOrCreateModuleType().Fields.Add(new FieldDefinition(
            "Field",
            FieldAttributes.Static,
            invalidCorLib.CreateTypeReference("", "TestType").ToTypeSignature(false)
        ));

        using var stream = new MemoryStream();
        assembly.WriteManifest(stream);

        var image = PEImage.FromBytes(stream.ToArray(), TestReaderParameters.PEReaderParameters);

        Assert.True(TargetRuntimeProber.TryGetLikelyTargetRuntime(image, out var targetRuntime));
        Assert.Equal(DotNetRuntimeInfo.NetFramework(4, 0), targetRuntime);

        var newModule = ModuleDefinition.FromImage(image, TestReaderParameters);

        Assert.Equal(targetRuntime, newModule.OriginalTargetRuntime);
        Assert.Equal<AssemblyDescriptor>(
            KnownCorLibs.MsCorLib_v4_0_0_0,
            newModule.CorLibTypeFactory.CorLibScope.GetAssembly()!,
            SignatureComparer.Default
        );
    }

    [Fact]
    public void UnsupportedCorLibVersionReturnsNetFramework40()
    {
        // https://github.com/Washi1337/AsmResolver/issues/790

        var unsupportedCorLib = new AssemblyReference(
            "mscorlib",
            new Version(ushort.MaxValue, ushort.MaxValue, ushort.MaxValue, ushort.MaxValue)
        );

        var runtimeInfo = TargetRuntimeProber.ExtractDotNetRuntimeInfo(unsupportedCorLib);

        Assert.Equal(DotNetRuntimeInfo.NetFramework(4, 0), runtimeInfo);
    }

    private static PEImage PrepareImageWithTargetFrameworkAttribute(AssemblyReference corlib, string name, string displayName)
    {
        var assembly = new AssemblyDefinition("TestAssembly", new Version(1, 0, 0, 0));
        var module = new ModuleDefinition("TestAssembly.dll", corlib);
        assembly.Modules.Add(module);

        var ctor = corlib
            .CreateTypeReference("System.Runtime.Versioning", "TargetFrameworkAttribute")
            .CreateMemberReference(".ctor", MethodSignature.CreateInstance(module.CorLibTypeFactory.Void, [module.CorLibTypeFactory.String]));

        assembly.CustomAttributes.Add(new CustomAttribute(ctor, new CustomAttributeSignature(
            fixedArguments: [new CustomAttributeArgument(module.CorLibTypeFactory.String, name)],
            namedArguments:
            [
                new(CustomAttributeArgumentMemberType.Property, "FrameworkDisplayName", module.CorLibTypeFactory.String,
                    new CustomAttributeArgument(module.CorLibTypeFactory.String, displayName))
            ]
        )));

        return module.ToPEImage(new ManagedPEImageBuilder());
    }

    [Theory]
    [InlineData(".NETFramework,Version=v4.8", ".NET Framework 4.8", 4, 8, null)]
    [InlineData(".NETFramework,Version=v4.7.2", ".NET Framework 4.7.2", 4, 7, 2)]
    public void InferSpecificFrameworkFronAttribute(string name, string displayName, int major, int minor, int? revision)
    {
        var image = PrepareImageWithTargetFrameworkAttribute(KnownCorLibs.MsCorLib_v4_0_0_0, name, displayName);

        Assert.True(TargetRuntimeProber.TryGetLikelyTargetRuntime(image, out var targetRuntime));

        var expected = revision.HasValue
            ? DotNetRuntimeInfo.NetFramework(major, minor, revision.Value)
            :  DotNetRuntimeInfo.NetFramework(major, minor);

        Assert.Equal(expected, targetRuntime);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void InvalidFrameworkAttributeShouldDefaultToCorLib(int actualVersion)
    {
        var image = PrepareImageWithTargetFrameworkAttribute(
            actualVersion == 2
                ? KnownCorLibs.MsCorLib_v2_0_0_0
                : KnownCorLibs.MsCorLib_v4_0_0_0,
            ".NETFramework,Version=v2.999999999999",
            ".NET Framework 2.999999999999"
        );

        Assert.True(TargetRuntimeProber.TryGetLikelyTargetRuntime(image, out var targetRuntime));
        Assert.Equal(DotNetRuntimeInfo.NetFramework(actualVersion, 0), targetRuntime);
    }

    [Fact]
    public void FrameworkAttributeShouldBeIgnoredIfMajorVersionMismatches()
    {
        var image = PrepareImageWithTargetFrameworkAttribute(
                KnownCorLibs.MsCorLib_v2_0_0_0,
            ".NETFramework,Version=v4.7.2",
            ".NET Framework 4.7.2"
        );

        Assert.True(TargetRuntimeProber.TryGetLikelyTargetRuntime(image, out var targetRuntime));
        Assert.Equal(DotNetRuntimeInfo.NetFramework(2, 0), targetRuntime);
    }
}
