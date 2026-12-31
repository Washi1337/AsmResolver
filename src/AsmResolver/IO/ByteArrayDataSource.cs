using System;

namespace AsmResolver.IO
{
    /// <summary>
    /// Provides a <see cref="IDataSource"/> wrapper around a raw byte array.
    /// </summary>
    public sealed class ByteArrayDataSource : IDataSource
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
        , ISpanDataSource, ISpanAccessibleDataSource
#endif
    {
        private readonly byte[] _data;

        /// <summary>
        /// Creates a new instance of the <see cref="ByteArrayDataSource"/> class.
        /// </summary>
        /// <param name="data">The raw data to read from.</param>
        public ByteArrayDataSource(byte[] data)
            : this(data, 0)
        {
        }

        /// <summary>
        /// Creates a new instance of the <see cref="ByteArrayDataSource"/> class.
        /// </summary>
        /// <param name="data">The raw data to read from.</param>
        /// <param name="baseAddress">The base address to use.</param>
        public ByteArrayDataSource(byte[] data, ulong baseAddress)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            BaseAddress = baseAddress;
        }

        /// <inheritdoc />
        public ulong BaseAddress
        {
            get;
        }

        /// <inheritdoc />
        public byte this[ulong address] => _data[address - BaseAddress];

        /// <inheritdoc />
        public ulong Length => (ulong) _data.Length;

        /// <summary>
        /// Constructs a new binary stream reader on the provided byte array.
        /// </summary>
        /// <param name="data">The byte array to read.</param>
        /// <returns>The stream reader.</returns>
        [Obsolete("Use the constructor of AsmResolver.IO.BinaryStreamReader instead.")]
        public static BinaryStreamReader CreateReader(byte[] data) => new(data);

        /// <inheritdoc />
        public bool IsValidAddress(ulong address) => address - BaseAddress < (ulong) _data.Length;

        /// <inheritdoc />
        public int ReadBytes(ulong address, byte[] buffer, int index, int count)
        {
            int relativeIndex = (int) (address - BaseAddress);
            int actualLength = Math.Min(count, _data.Length - relativeIndex);
            Buffer.BlockCopy(_data, relativeIndex, buffer, index, actualLength);
            return actualLength;
        }

#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
        /// <summary>
        /// Gets the backing data as a span.
        /// </summary>
        public ReadOnlySpan<byte> AsSpan() => _data.AsSpan();

        /// <inheritdoc />
        public bool TryGetSpan(ulong address, int length, out ReadOnlySpan<byte> span)
        {
            if (length < 0 || address >= (ulong) (_data.Length - length))
            {
                span = ReadOnlySpan<byte>.Empty;
                return false;
            }

            span = _data.AsSpan((int) address, length);
            return true;
        }

        /// <inheritdoc />
        public int ReadBytes(ulong address, Span<byte> buffer)
        {
            int relativeIndex = (int) (address - BaseAddress);
            int actualLength = Math.Min(buffer.Length, _data.Length - relativeIndex);
            _data.AsSpan(relativeIndex, actualLength).CopyTo(buffer);
            return actualLength;
        }
#endif
    }
}
