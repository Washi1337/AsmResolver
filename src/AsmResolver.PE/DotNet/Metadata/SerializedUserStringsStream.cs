using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using AsmResolver.IO;

#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
using System.Buffers.Binary;
using System.Runtime.InteropServices;
#endif

namespace AsmResolver.PE.DotNet.Metadata
{
    /// <summary>
    /// Provides an implementation of a user-strings stream that obtains strings from a readable segment in a file.
    /// </summary>
    public class SerializedUserStringsStream : UserStringsStream
    {
        private readonly ConcurrentDictionary<uint, string?> _cachedStrings = new();
        private readonly BinaryStreamReader _reader;

        /// <summary>
        /// Creates a new user-strings stream with the provided byte array as the raw contents of the stream.
        /// </summary>
        /// <param name="rawData">The raw contents of the stream.</param>
        public SerializedUserStringsStream(byte[] rawData)
            : this(DefaultName, new BinaryStreamReader(rawData))
        {
        }

        /// <summary>
        /// Creates a new user-strings stream with the provided byte array as the raw contents of the stream.
        /// </summary>
        /// <param name="name">The name of the stream.</param>
        /// <param name="rawData">The raw contents of the stream.</param>
        public SerializedUserStringsStream(string name, byte[] rawData)
            : this(name, new BinaryStreamReader(rawData))
        {
        }

        /// <summary>
        /// Creates a new user-strings stream with the provided file segment reader as the raw contents of the stream.
        /// </summary>
        /// <param name="name">The name of the stream.</param>
        /// <param name="reader">The raw contents of the stream.</param>
        public SerializedUserStringsStream(string name, BinaryStreamReader reader)
            : base(name)
        {
            _reader = reader;
            Offset = reader.Offset;
            Rva = reader.Rva;
        }

        /// <inheritdoc />
        public override bool CanRead => true;

        /// <inheritdoc />
        public override BinaryStreamReader CreateReader() => _reader.Fork();

        /// <inheritdoc />
        public override uint GetPhysicalSize() => _reader.Length;

        /// <inheritdoc />
        public override void Write(BinaryStreamWriter writer) => _reader.Fork().WriteToOutput(writer);

        /// <inheritdoc />
        public override string? GetStringByIndex(uint index)
        {
            index &= 0x00FFFFFF;

            if (!_cachedStrings.TryGetValue(index, out string? value) && index < _reader.Length)
            {
                var stringsReader = _reader.ForkRelative(index);

                // Try read length.
                if (stringsReader.TryReadCompressedUInt32(out uint length))
                {
                    if (length == 0)
                        return string.Empty;

#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
                    // Read unicode bytes.
                    Span<byte> data = length <= 256 ? stackalloc byte[(int) length] : new byte[(int) length];
                    int actualLength = stringsReader.ReadBytes(data);

                    // Exclude the terminator byte if we were able to read the string in its entirety.
                    if (actualLength == length)
                        actualLength--;

                    // Ensure even count (in case corrupted or cut-off).
                    actualLength &= ~1;

                    // Decode.
                    value = Decode(data[..actualLength]);
#else
                    // Read unicode bytes.
                    byte[] data = new byte[length];
                    int actualLength = stringsReader.ReadBytes(data, 0, (int) length);

                    // Exclude the terminator byte if we were able to read the string in its entirety.
                    if (actualLength == length)
                        actualLength--;

                    // Ensure even count (in case corrupted or cut-off).
                    actualLength &= ~1;

                    // Decode.
                    value = Decode(data, actualLength);
#endif
                }

                _cachedStrings.TryAdd(index, value);
            }

            return value;
        }

#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
        private static string Decode(ReadOnlySpan<byte> data)
        {
            return BitConverter.IsLittleEndian
                ? new string(MemoryMarshal.Cast<byte, char>(data))
                : DecodeSlow(data);

            static string DecodeSlow(ReadOnlySpan<byte> data)
            {
                Span<char> chars = data.Length <= 128 ? stackalloc char[data.Length / 2] : new char[data.Length / 2];
                for (int i = 0; i < data.Length; i += 2)
                    chars[i / 2] = (char) BinaryPrimitives.ReadUInt16LittleEndian(data[i..]);
                return new string(chars);
            }
        }
#else
        private static unsafe string Decode(byte[] data, int length)
        {
            if (BitConverter.IsLittleEndian)
            {
                fixed (byte* ptr = data)
                {
                    return new string((char*) ptr, 0, length / 2);
                }
            }

            return DecodeSlow(data, length);

            static string DecodeSlow(byte[] data, int length)
            {
                char[] chars = new char[length / 2];
                for (int i = 0; i < length; i += 2)
                    chars[i / 2] = (char) (data[i] | data[i + 1] << 8);
                return new string(chars);
            }
        }
#endif

        /// <inheritdoc />
        public override bool TryFindStringIndex(string value, out uint index)
        {
            if (value == string.Empty)
            {
                index = 0;
                return true;
            }

            uint byteCount = (uint) (value.Length * sizeof(ushort)) + sizeof(byte);
            uint totalLength = byteCount.GetCompressedSize() + byteCount;

            var reader = _reader.Fork();
            while (reader.CanRead(totalLength))
            {
                index = reader.RelativeOffset;

                if (reader.TryReadCompressedUInt32(out uint length) && length == byteCount && reader.CanRead(length))
                {
                    int i = 0;
                    for (; i < value.Length; i++)
                    {
                        if (value[i] != reader.ReadUInt16())
                            break;
                    }

                    if (i == value.Length && reader.CanRead(sizeof(byte)) && reader.ReadByte() is 0x00 or 0x01)
                        return true;
                }

                reader.RelativeOffset = index + 1;
            }

            index = 0;
            return false;
        }

        /// <inheritdoc />
        public override IEnumerable<(uint Index, string String)> EnumerateStrings()
        {
            uint currentIndex = 1;

            while (currentIndex < _reader.Length)
            {
                string? result = GetStringByIndex(currentIndex);

                if (result is null)
                    break;

                yield return (currentIndex, result);

                uint byteCount = (uint) Encoding.Unicode.GetByteCount(result) + 1;

                currentIndex += byteCount.GetCompressedSize();
                currentIndex += byteCount;
            }
        }
    }
}
