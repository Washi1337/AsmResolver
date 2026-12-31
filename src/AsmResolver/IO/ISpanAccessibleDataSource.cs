#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
using System;

namespace AsmResolver.IO;

/// <summary>
/// Represents a data source that can be directly accessed through spans.
/// </summary>
public interface ISpanAccessibleDataSource : IDataSource
{
    /// <summary>
    /// Attempts to obtain a readonly backing span from the data source.
    /// </summary>
    /// <param name="address">The starting address to read from.</param>
    /// <param name="length">The length of the buffer to read.</param>
    /// <param name="span">The resulting span.</param>
    /// <returns><c>true</c> if the span was created successfully, <c>false</c> otherwise.</returns>
    bool TryGetSpan(ulong address, int length, out ReadOnlySpan<byte> span);
}
#endif
