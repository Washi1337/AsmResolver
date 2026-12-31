using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using AsmResolver.DotNet.Signatures;

namespace AsmResolver.DotNet
{
    /// <summary>
    /// Provides a list of common references to implementations of the Common Object Runtime (COR) library.
    /// </summary>
    public static class KnownCorLibs
    {
        // Cached instances of on-demand versions of System.Runtime / System.Private.CoreLib to ensure we always
        // support a valid corlib for future versions of .NET released after the currently running version of AsmResolver.
        private static readonly ConcurrentDictionary<int, AssemblyReference> FutureSystemRuntimeRefs = new();
        private static readonly ConcurrentDictionary<int, AssemblyReference> FutureSystemPrivateCorLibRefs = new();

        /// <summary>
        /// A collection of references to all known implementations of the Common Object Runtime (COR) library.
        /// </summary>
        public static readonly ICollection<AssemblyReference> KnownCorLibReferences;

        /// <summary>
        /// A collection of names of known implementations of the common runtime library.
        /// </summary>
        public static readonly ICollection<string> KnownCorLibNames;

        /// <summary>
        /// A collection of names of known implementations of the common runtime library.
        /// </summary>
        public static readonly ICollection<Utf8String> KnownCorLibUtf8Names;

        /// <summary>
        /// References mscorlib.dll, Version=2.0.0.0, PublicKeyToken=B77A5C561934E089. This is used by .NET assemblies
        /// targeting the .NET Framework 2.0, 3.0 and 3.5.
        /// </summary>
        public static readonly AssemblyReference MsCorLib_v2_0_0_0 = new("mscorlib",
            new Version(2, 0, 0, 0), false, [
                0xB7, 0x7A, 0x5C, 0x56, 0x19, 0x34, 0xE0, 0x89
            ]);

        /// <summary>
        /// References mscorlib.dll, Version=4.0.0.0, PublicKeyToken=B77A5C561934E089. This is used by .NET assemblies
        /// targeting the .NET Framework 4.0 and later.
        /// </summary>
        public static readonly AssemblyReference MsCorLib_v4_0_0_0 = new("mscorlib",
            new Version(4, 0, 0, 0), false, [
                0xB7, 0x7A, 0x5C, 0x56, 0x19, 0x34, 0xE0, 0x89
            ]);

        /// <summary>
        /// References mscorlib.dll, Version=2.0.5.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET assemblies
        /// targeting Microsoft Silverlight 4.0, as well as some other legacy profiles.
        /// </summary>
        public static readonly AssemblyReference MsCorLib_v2_0_5_0 = new("mscorlib",
            new Version(2, 0, 5, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References mscorlib.dll, Version=5.0.5.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET assemblies
        /// targeting Microsoft Silverlight 5.0.
        /// </summary>
        public static readonly AssemblyReference MsCorLib_v5_0_5_0 = new("mscorlib",
            new Version(5, 0, 5, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References mscorlib.dll, Version=255.255.255.255, PublicKeyToken=B77A5C561934E089. This is used by .NET
        /// assemblies targeting Windows Runtime (WinRT).
        /// </summary>
        public static readonly AssemblyReference MsCorLib_v255_255_255_255 = new("mscorlib",
            new Version(255, 255, 255, 255), false, [
                0xB7, 0x7A, 0x5C, 0x56, 0x19, 0x34, 0xE0, 0x89
            ]);

        /// <summary>
        /// References System.Private.CoreLib.dll, Version=4.0.0.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET
        /// assemblies targeting .NET Core 1.0 and later.
        /// </summary>
        public static readonly AssemblyReference SystemPrivateCoreLib_v4_0_0_0 = new("System.Private.CoreLib",
            new Version(4, 0, 0, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References System.Private.CoreLib.dll, Version=5.0.0.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET
        /// assemblies targeting .NET 5.0.
        /// </summary>
        public static readonly AssemblyReference SystemPrivateCoreLib_v5_0_0_0 = new("System.Private.CoreLib",
            new Version(5, 0, 0, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References System.Private.CoreLib.dll, Version=6.0.0.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET
        /// assemblies targeting .NET 6.0.
        /// </summary>
        public static readonly AssemblyReference SystemPrivateCoreLib_v6_0_0_0 = new("System.Private.CoreLib",
            new Version(6, 0, 0, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References System.Private.CoreLib.dll, Version=7.0.0.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET
        /// assemblies targeting .NET 7.0.
        /// </summary>
        public static readonly AssemblyReference SystemPrivateCoreLib_v7_0_0_0 = new("System.Private.CoreLib",
            new Version(7, 0, 0, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References System.Private.CoreLib.dll, Version=8.0.0.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET
        /// assemblies targeting .NET 8.0.
        /// </summary>
        public static readonly AssemblyReference SystemPrivateCoreLib_v8_0_0_0 = new("System.Private.CoreLib",
            new Version(8, 0, 0, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References System.Private.CoreLib.dll, Version=9.0.0.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET
        /// assemblies targeting .NET 9.0.
        /// </summary>
        public static readonly AssemblyReference SystemPrivateCoreLib_v9_0_0_0 = new("System.Private.CoreLib",
            new Version(9, 0, 0, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References System.Private.CoreLib.dll, Version=10.0.0.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET
        /// assemblies targeting .NET 10.0.
        /// </summary>
        public static readonly AssemblyReference SystemPrivateCoreLib_v10_0_0_0 = new("System.Private.CoreLib",
            new Version(10, 0, 0, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References System.Private.CoreLib.dll, Version=11.0.0.0, PublicKeyToken=7CEC85D7BEA7798E. This is used by .NET
        /// assemblies targeting .NET 11.0.
        /// </summary>
        public static readonly AssemblyReference SystemPrivateCoreLib_v11_0_0_0 = new("System.Private.CoreLib",
            new Version(11, 0, 0, 0), false, [
                0x7C, 0xEC, 0x85, 0xD7, 0xBE, 0xA7, 0x79, 0x8E
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=4.0.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET standard 1.0 and 1.1.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v4_0_0_0 = new("System.Runtime",
            new Version(4, 0, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=4.0.10.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET standard 1.2.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v4_0_10_0 = new("System.Runtime",
            new Version(4, 0, 10, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=4.0.20.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET standard 1.3 and 1.4.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v4_0_20_0 = new("System.Runtime",
            new Version(4, 0, 20, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=4.1.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET standard 1.5, 1.6 and 1.7, and .NET Core 1.0 and 1.1.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v4_1_0_0 = new("System.Runtime",
            new Version(4, 1, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=4.2.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET Core 2.0.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v4_2_0_0 = new("System.Runtime",
            new Version(4, 2, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=4.2.1.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET Core 2.1, 2.2 and 3.0.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v4_2_1_0 = new("System.Runtime",
            new Version(4, 2, 1, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=4.2.2.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET Core 3.1.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v4_2_2_0 = new("System.Runtime",
            new Version(4, 2, 2, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=5.0.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET 5.0.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v5_0_0_0 = new("System.Runtime",
            new Version(5, 0, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=6.0.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET 6.0.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v6_0_0_0 = new("System.Runtime",
            new Version(6, 0, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=7.0.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET 7.0.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v7_0_0_0 = new("System.Runtime",
            new Version(7, 0, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=8.0.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET 8.0.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v8_0_0_0 = new("System.Runtime",
            new Version(8, 0, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=9.0.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET 9.0.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v9_0_0_0 = new("System.Runtime",
            new Version(9, 0, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=10.0.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET 10.0.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v10_0_0_0 = new("System.Runtime",
            new Version(10, 0, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References System.Runtime.dll, Version=11.0.0.0, PublicKeyToken=B03F5F7F11D50A3A. This is used by .NET
        /// assemblies targeting .NET 11.0.
        /// </summary>
        public static readonly AssemblyReference SystemRuntime_v11_0_0_0 = new("System.Runtime",
            new Version(11, 0, 0, 0), false, [
                0xB0, 0x3F, 0x5F, 0x7F, 0x11, 0xD5, 0x0A, 0x3A
            ]);

        /// <summary>
        /// References netstandard.dll, Version=2.0.0.0, PublicKeyToken=CC7B13FFCD2DDD51. This is used by .NET
        /// assemblies targeting .NET standard 2.0.
        /// </summary>
        public static readonly AssemblyReference NetStandard_v2_0_0_0 = new("netstandard",
            new Version(2, 0, 0, 0), false, [
                0xCC, 0x7B, 0x13, 0xFF, 0xCD, 0x2D, 0xDD, 0x51
            ]);

        /// <summary>
        /// References netstandard.dll, Version=2.1.0.0, PublicKeyToken=CC7B13FFCD2DDD51. This is used by .NET
        /// assemblies targeting .NET standard 2.1.
        /// </summary>
        public static readonly AssemblyReference NetStandard_v2_1_0_0 = new("netstandard",
            new Version(2, 1, 0, 0), false, [
                0xCC, 0x7B, 0x13, 0xFF, 0xCD, 0x2D, 0xDD, 0x51
            ]);

        static KnownCorLibs()
        {
            KnownCorLibReferences = new HashSet<AssemblyReference>(SignatureComparer.Default)
            {
                NetStandard_v2_0_0_0,
                NetStandard_v2_1_0_0,
                MsCorLib_v2_0_0_0,
                MsCorLib_v2_0_5_0,
                MsCorLib_v4_0_0_0,
                MsCorLib_v5_0_5_0,
                MsCorLib_v255_255_255_255,
                SystemRuntime_v4_0_0_0,
                SystemRuntime_v4_0_10_0,
                SystemRuntime_v4_0_20_0,
                SystemRuntime_v4_1_0_0,
                SystemRuntime_v4_2_0_0,
                SystemRuntime_v4_2_1_0,
                SystemRuntime_v4_2_2_0,
                SystemRuntime_v5_0_0_0,
                SystemRuntime_v6_0_0_0,
                SystemRuntime_v7_0_0_0,
                SystemRuntime_v8_0_0_0,
                SystemRuntime_v9_0_0_0,
                SystemRuntime_v10_0_0_0,
                SystemRuntime_v11_0_0_0,
                SystemPrivateCoreLib_v4_0_0_0,
                SystemPrivateCoreLib_v5_0_0_0,
                SystemPrivateCoreLib_v6_0_0_0,
                SystemPrivateCoreLib_v7_0_0_0,
                SystemPrivateCoreLib_v8_0_0_0,
                SystemPrivateCoreLib_v9_0_0_0,
                SystemPrivateCoreLib_v10_0_0_0,
                SystemPrivateCoreLib_v11_0_0_0,
            };

            KnownCorLibNames = new HashSet<string>(KnownCorLibReferences.Select(r => r.Name!.Value));
            KnownCorLibUtf8Names = new HashSet<Utf8String>(KnownCorLibReferences.Select(r => r.Name!));
        }

        /// <summary>
        /// Obtains a reference to the default core lib for the provided .NET target runtime.
        /// </summary>
        /// <param name="runtimeInfo">The runtime to target.</param>
        /// <returns>The reference to the default core lib.</returns>
        /// <exception cref="ArgumentException">The runtime information is invalid or unsupported.</exception>
        public static AssemblyReference FromRuntimeInfo(DotNetRuntimeInfo runtimeInfo)
        {
            if (runtimeInfo.IsNetFramework)
                return SelectFrameworkCorLib(runtimeInfo.Version);

            if (runtimeInfo.IsNetStandard)
                return SelectNetStandardCorLib(runtimeInfo.Version)
                    ?? throw new ArgumentException(
                        $"Invalid or unsupported .NET standard version {runtimeInfo.Version}.");

            if (runtimeInfo.IsNetCoreApp)
                return SelectNetCoreCorLib(runtimeInfo.Version)
                    ?? throw new ArgumentException(
                        $"Invalid or unsupported .NET or .NET Core version {runtimeInfo.Version}.");

            if (runtimeInfo.IsSilverlight)
                return SelectSilverlightCorLib(runtimeInfo.Version)
                    ?? throw new ArgumentException(
                        $"Invalid or unsupported Silverlight version {runtimeInfo.Version}.");

            throw new ArgumentException($"Invalid or unsupported runtime version {runtimeInfo}.");
        }

        /// <summary>
        /// Obtains a reference to the assumed implementation core lib for the provided .NET target runtime.
        /// </summary>
        /// <param name="runtimeInfo">The runtime to target.</param>
        /// <returns>The reference to the assumed implementation core lib.</returns>
        /// <exception cref="ArgumentException">The runtime information is invalid or unsupported.</exception>
        public static AssemblyReference? TryImplFromRuntimeInfo(DotNetRuntimeInfo runtimeInfo)
        {
            if (runtimeInfo.IsNetStandard)
                return null;

            if (runtimeInfo.IsNetFramework)
                return SelectFrameworkCorLib(runtimeInfo.Version);

            if (runtimeInfo.IsNetCoreApp)
                return SelectNetCoreImplCorLib(runtimeInfo.Version)
                    ?? throw new ArgumentException(
                        $"Invalid or unsupported .NET or .NET Core version {runtimeInfo.Version}.");

            if (runtimeInfo.IsSilverlight)
                return SelectSilverlightCorLib(runtimeInfo.Version)
                    ?? throw new ArgumentException(
                        $"Invalid or unsupported Silverlight version {runtimeInfo.Version}.");

            if (runtimeInfo.IsNetCore || runtimeInfo.IsNetPortable)
                return null;

            throw new ArgumentException($"Invalid or unsupported runtime version {runtimeInfo}.");
        }

        internal static bool IsSupportedRuntime(in DotNetRuntimeInfo runtimeInfo)
        {
            if (runtimeInfo.IsNetFramework)
                return true;

            if (runtimeInfo.IsNetStandard)
                return SelectNetStandardCorLib(runtimeInfo.Version) is not null;

            if (runtimeInfo.IsNetCoreApp)
                return SelectNetCoreImplCorLib(runtimeInfo.Version) is not null;

            if (runtimeInfo.IsSilverlight)
                return SelectSilverlightCorLib(runtimeInfo.Version) is not null;

            return false;
        }

        private static AssemblyReference SelectFrameworkCorLib(Version version) => version.Major < 4
            ? MsCorLib_v2_0_0_0
            : MsCorLib_v4_0_0_0;

        private static AssemblyReference? SelectSilverlightCorLib(Version version)
        {
            return (version.Major, version.Minor) switch
            {
                (4, 0) => MsCorLib_v2_0_5_0,
                (5, 0) => MsCorLib_v5_0_5_0,
                _ => null
            };
        }

        private static AssemblyReference? SelectNetStandardCorLib(Version version)
        {
            return (version.Major, version.Minor) switch
            {
                (1, 0 or 1) => SystemRuntime_v4_0_0_0,
                (1, 2) => SystemRuntime_v4_0_10_0,
                (1, 3 or 4) => SystemRuntime_v4_0_20_0,
                (1, 5 or 6 or 7) => SystemRuntime_v4_1_0_0,
                (2, 0) => NetStandard_v2_0_0_0,
                (2, 1) => NetStandard_v2_1_0_0,
                _ => null
            };
        }

        private static AssemblyReference? SelectNetCoreCorLib(Version version)
        {
            return (version.Major, version.Minor) switch
            {
                (1, 0 or 1) => SystemRuntime_v4_1_0_0,
                (2, 0) => SystemRuntime_v4_2_0_0,
                (2, 1) or (3, 0) => SystemRuntime_v4_2_1_0,
                (3, 1) => SystemRuntime_v4_2_2_0,
                (5, 0) => SystemRuntime_v5_0_0_0,
                (6, 0) => SystemRuntime_v6_0_0_0,
                (7, 0) => SystemRuntime_v7_0_0_0,
                (8, 0) => SystemRuntime_v8_0_0_0,
                (9, 0) => SystemRuntime_v9_0_0_0,
                (10, 0) => SystemRuntime_v10_0_0_0,
                (11, 0) => SystemRuntime_v11_0_0_0,
                (var major, 0) => FutureSystemRuntimeRefs.GetOrAdd(major, m=> new AssemblyReference(
                    SystemRuntime_v11_0_0_0.Name,
                    new Version(m, 0,0,0),
                    false,
                    SystemRuntime_v11_0_0_0.GetPublicKeyToken() // Assuming pubkey token does not change.
                )),
                _ => null
            };
        }

        private static AssemblyReference? SelectNetCoreImplCorLib(Version version)
        {
            return (version.Major, version.Minor) switch
            {
                (1, 0 or 1) or (2, 0 or 1 or 2) or (3,0 or 1) => SystemPrivateCoreLib_v4_0_0_0,
                (5, 0) => SystemPrivateCoreLib_v5_0_0_0,
                (6, 0) => SystemPrivateCoreLib_v6_0_0_0,
                (7, 0) => SystemPrivateCoreLib_v7_0_0_0,
                (8, 0) => SystemPrivateCoreLib_v8_0_0_0,
                (9, 0) => SystemPrivateCoreLib_v9_0_0_0,
                (10, 0) => SystemPrivateCoreLib_v10_0_0_0,
                (11, 0) => SystemPrivateCoreLib_v11_0_0_0,
                (var major, 0) => FutureSystemPrivateCorLibRefs.GetOrAdd(major, m=> new AssemblyReference(
                    SystemPrivateCoreLib_v11_0_0_0.Name,
                    new Version(m, 0,0,0),
                    false,
                    SystemPrivateCoreLib_v11_0_0_0.GetPublicKeyToken() // Assuming pubkey token does not change.
                )),
                _ => null
            };
        }

    }
}
