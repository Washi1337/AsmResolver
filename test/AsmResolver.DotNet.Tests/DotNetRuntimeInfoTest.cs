using System;
using System.Reflection;
using AsmResolver.DotNet.Signatures;
using Xunit;

namespace AsmResolver.DotNet.Tests
{
    public class DotNetRuntimeInfoTest
    {
        [Theory]
        [InlineData(".NETFramework,Version=v2.0", DotNetRuntimeInfo.NetFrameworkName, 2, 0, null)]
        [InlineData(".NETFramework,Version=v3.5", DotNetRuntimeInfo.NetFrameworkName, 3, 5, null)]
        [InlineData(".NETFramework,Version=v4.0", DotNetRuntimeInfo.NetFrameworkName, 4, 0, null)]
        [InlineData(".NETFramework,Version=v4.7.2", DotNetRuntimeInfo.NetFrameworkName, 4, 7, 2)]
        [InlineData(".NETFramework,Version=v4.8", DotNetRuntimeInfo.NetFrameworkName, 4, 8, null)]
        [InlineData(".NETStandard,Version=v1.0", DotNetRuntimeInfo.NetStandardName, 1, 0, null)]
        [InlineData(".NETStandard,Version=v2.0", DotNetRuntimeInfo.NetStandardName, 2, 0, null)]
        [InlineData(".NETCoreApp,Version=v2.0", DotNetRuntimeInfo.NetCoreAppName, 2, 0, null)]
        [InlineData(".NETCoreApp,Version=v5.0", DotNetRuntimeInfo.NetCoreAppName, 5, 0, null)]
        [InlineData(".NETCoreApp,Version=v10.0", DotNetRuntimeInfo.NetCoreAppName, 10, 0, null)]
        [InlineData(".NETCore,Version=v4.5", DotNetRuntimeInfo.NetCoreName, 4, 5, null)]
        [InlineData(".NETPortable,Version=v4.6", DotNetRuntimeInfo.NetPortableName, 4, 6, null)]
        public void Parse(string name, string expectedFramework, int major, int minor, int? revision)
        {
            var expected = revision.HasValue
                ? new DotNetRuntimeInfo(expectedFramework, new Version(major, minor, revision.Value))
                : new DotNetRuntimeInfo(expectedFramework, new Version(major, minor));

            Assert.Equal(expected, DotNetRuntimeInfo.Parse(name));
        }

        [Theory]
        [InlineData(".NETFramework,Version=v2.0", "mscorlib, Version=2.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
        [InlineData(".NETFramework,Version=v3.5", "mscorlib, Version=2.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
        [InlineData(".NETFramework,Version=v4.0", "mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
        [InlineData(".NETStandard,Version=v1.0", "System.Runtime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")]
        [InlineData(".NETStandard,Version=v2.0", "netstandard, Version=2.0.0.0, Culture=neutral, PublicKeyToken=cc7b13ffcd2ddd51")]
        [InlineData(".NETCoreApp,Version=v2.0", "System.Runtime, Version=4.2.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")]
        [InlineData(".NETCoreApp,Version=v5.0", "System.Runtime, Version=5.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")]
        [InlineData(".NETCoreApp,Version=v10.0", "System.Runtime, Version=10.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")]
        public void DefaultCorLib(string name, string expectedCorLib)
        {
            Assert.Equal<AssemblyDescriptor>(
                new ReflectionAssemblyDescriptor(new AssemblyName(expectedCorLib)),
                DotNetRuntimeInfo.Parse(name).GetDefaultCorLib(),
                SignatureComparer.Default
            );
        }

        [Theory]
        [InlineData("net20", DotNetRuntimeInfo.NetFrameworkName, 2, 0)]
        [InlineData("net35", DotNetRuntimeInfo.NetFrameworkName, 3, 5)]
        [InlineData("net40", DotNetRuntimeInfo.NetFrameworkName, 4, 0)]
        [InlineData("net47", DotNetRuntimeInfo.NetFrameworkName, 4, 7)]
        [InlineData("net472", DotNetRuntimeInfo.NetFrameworkName, 4, 7)]
        [InlineData("netstandard2.0", DotNetRuntimeInfo.NetStandardName, 2, 0)]
        [InlineData("netcoreapp2.1", DotNetRuntimeInfo.NetCoreAppName, 2,1)]
        [InlineData("net5.0", DotNetRuntimeInfo.NetCoreAppName, 5, 0)]
        [InlineData("net8.0", DotNetRuntimeInfo.NetCoreAppName, 8, 0)]
        [InlineData("net10.0", DotNetRuntimeInfo.NetCoreAppName, 10, 0)]
        public void ParseMoniker(string tfm, string expectedFramework, int major, int minor)
        {
            Assert.Equal(
                new DotNetRuntimeInfo(expectedFramework, new Version(major, minor)),
                DotNetRuntimeInfo.ParseMoniker(tfm)
            );
        }

        [Theory]
        [InlineData(".NETFramework,Version=v2.0")]
        [InlineData(".NETFramework,Version=v3.5")]
        [InlineData(".NETFramework,Version=v4.0")]
        [InlineData(".NETStandard,Version=v1.0")]
        [InlineData(".NETStandard,Version=v2.0")]
        [InlineData(".NETCoreApp,Version=v2.0")]
        [InlineData(".NETCoreApp,Version=v5.0")]
        [InlineData(".NETCoreApp,Version=v10.0")]
        [InlineData(".NETCore,Version=v4.5")]
        [InlineData(".NETPortable,Version=v4.6")]
        public void GetAssumedImplCorLibDoesNotThrow(string name)
        {
            try
            {
                DotNetRuntimeInfo.Parse(name).GetAssumedImplCorLib();
            }
            catch (Exception ex)
            {
                Assert.Fail(ex.ToString());
            }
        }
    }
}
