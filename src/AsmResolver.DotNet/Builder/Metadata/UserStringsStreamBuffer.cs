using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using AsmResolver.IO;
using AsmResolver.PE.DotNet.Metadata;

#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
using System.Buffers.Binary;
#endif

namespace AsmResolver.DotNet.Builder.Metadata
{
    /// <summary>
    /// Provides a mutable buffer for building up a user-strings stream in a .NET portable executable.
    /// </summary>
    public class UserStringsStreamBuffer : IMetadataStreamBuffer
    {
        private readonly MemoryStream _rawStream = new();
        private readonly BinaryStreamWriter _writer;
        private readonly Dictionary<string, uint> _strings = new();

        /// <summary>
        /// Creates a new user-strings stream buffer with the default user-strings stream name.
        /// </summary>
        public UserStringsStreamBuffer()
            : this(UserStringsStream.DefaultName)
        {
        }

        /// <summary>
        /// Creates a new user-strings stream buffer.
        /// </summary>
        /// <param name="name">The name of the stream.</param>
        public UserStringsStreamBuffer(string name)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            _writer = new BinaryStreamWriter(_rawStream);
            _writer.WriteByte(0);
        }

        /// <inheritdoc />
        public string Name
        {
            get;
        }

        /// <inheritdoc />
        public bool IsEmpty => _rawStream.Length <= 1;

        /// <summary>
        /// Imports the contents of a user strings stream and indexes all present strings.
        /// </summary>
        /// <param name="stream">The stream to import.</param>
        public void ImportStream(UserStringsStream stream)
        {
            MetadataStreamBufferHelper.CloneBlobHeap(stream, _writer, (index, newIndex) =>
            {
                if (stream.GetStringByIndex(index) is { } str)
                    _strings[str] = newIndex;
            });
        }

        /// <summary>
        /// Appends raw data to the stream.
        /// </summary>
        /// <param name="data">The data to append.</param>
        /// <returns>The index to the start of the data.</returns>
        /// <remarks>
        /// This method does not index the string. Calling <see cref="AppendRawData(byte[])"/> or <see cref="GetStringIndex" />
        /// on the same data will append the data a second time.
        /// </remarks>
        public uint AppendRawData(byte[] data)
        {
            uint offset = (uint) _rawStream.Length;
            _writer.WriteBytes(data, 0, data.Length);
            return offset;
        }

#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
        /// <summary>
        /// Appends raw data to the stream.
        /// </summary>
        /// <param name="data">The data to append.</param>
        /// <returns>The index to the start of the data.</returns>
        /// <remarks>
        /// This method does not index the string. Calling <see cref="AppendRawData(ReadOnlySpan{byte})"/> or <see cref="GetStringIndex" />
        /// on the same data will append the data a second time.
        /// </remarks>
        public uint AppendRawData(ReadOnlySpan<byte> data)
        {
            uint offset = (uint) _rawStream.Length;
            _writer.WriteBytes(data);
            return offset;
        }
#endif

        private uint AppendString(string? value)
        {
            uint offset = (uint) _rawStream.Length;

            if (value is null)
            {
                _writer.WriteByte(0);
                return offset;
            }

            // Measure total size + 1 byte terminator.
            int byteCount = value.Length * sizeof(char) + 1;

            // Write length.
            _writer.WriteCompressedUInt32((uint) byteCount);

            // Encode data.
#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
            Span<byte> rawData = byteCount <= 256 ? stackalloc byte[byteCount] : new byte[byteCount];
#else
            byte[] rawData = new byte[byteCount];
#endif

            Encode(rawData, value);
            rawData[byteCount - 1] = GetTerminatorByte(value);

            // Append raw data.
            AppendRawData(rawData);
            return offset;
        }

#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
        private static void Encode(Span<byte> output, ReadOnlySpan<char> value)
        {
            if (BitConverter.IsLittleEndian)
                MemoryMarshal.Cast<char, byte>(value).CopyTo(output);
            else
                EncodeSlow(output, value);

            static void EncodeSlow(Span<byte> output, ReadOnlySpan<char> data)
            {
                for (int i = 0; i < data.Length; i++)
                    BinaryPrimitives.WriteUInt16LittleEndian(output[(i * 2)..], data[i]);
            }
        }
#else
        private static unsafe void Encode(byte[] output, string value)
        {
            if (BitConverter.IsLittleEndian)
            {
                fixed (char* chars = value)
                {
                    Marshal.Copy((nint) chars, output, 0, output.Length - 1);
                }
            }
            else
            {
                EncodeSlow(output, value);
            }

            static void EncodeSlow(byte[] output, string data)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    char c = data[i];
                    output[i * 2] = (byte) c;
                    output[i * 2 + 1] = (byte) (c >> 8);
                }
            }
        }
#endif

        /// <summary>
        /// Gets the index to the provided user-string. If the string is not present in the buffer, it will be appended to
        /// the end of the stream.
        /// </summary>
        /// <param name="value">The user-string to lookup or add.</param>
        /// <returns>The index of the user-string.</returns>
        public uint GetStringIndex(string? value)
        {
            if (value is null)
                return 0;

            if (!_strings.TryGetValue(value, out uint offset))
            {
                offset = AppendString(value);
                _strings.Add(value, offset);
            }

            return offset;
        }

        private static byte GetTerminatorByte(string data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                char c = data[i];

                if (c >= 0x01 && c <= 0x08
                    || c >= 0x0E && c <= 0x1F
                    || c == 0x27
                    || c == 0x2D
                    || c == 0x7F
                    || c >= 0x100)
                {
                    return 1;
                }
            }

            return 0;
        }

        /// <summary>
        /// Serializes
        /// </summary>
        /// <returns></returns>
        public UserStringsStream CreateStream()
        {
            _writer.Align(4);
            return new SerializedUserStringsStream(Name, _rawStream.ToArray());
        }

        /// <inheritdoc />
        IMetadataStream IMetadataStreamBuffer.CreateStream() => CreateStream();
    }
}
