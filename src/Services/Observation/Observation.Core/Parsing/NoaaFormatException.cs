namespace Observation.Core.Parsing;

/// <summary>A NOAA file does not have the expected structure, so none of it is used.</summary>
public sealed class NoaaFormatException(string message, Exception? innerException = null)
    : Exception(message, innerException);
