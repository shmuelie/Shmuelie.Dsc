namespace Shmuelie.Dsc.Yaml;

/// <summary>
/// Exception thrown when YAML input cannot be parsed as valid YAML 1.2 Core Schema.
/// </summary>
public sealed class DscYamlException : FormatException
{
    /// <summary>
    /// Initializes a new <see cref="DscYamlException"/> with 1-based line and column location.
    /// </summary>
    /// <param name="message">The diagnostic error message.</param>
    /// <param name="line">The 1-based line number where the error occurred.</param>
    /// <param name="column">The 1-based column number where the error occurred.</param>
    /// <param name="innerException">Optional inner exception.</param>
    public DscYamlException(string message, int line, int column, Exception? innerException = null)
        : base($"YAML parse error at line {line}, column {column}: {message}", innerException)
    {
        Line = line;
        Column = column;
    }

    /// <summary>
    /// Gets the 1-based line number where the parse error occurred.
    /// </summary>
    public int Line { get; }

    /// <summary>
    /// Gets the 1-based column number where the parse error occurred.
    /// </summary>
    public int Column { get; }
}

/// <summary>
/// Configures formatting options when serializing models to YAML.
/// </summary>
public sealed record DscYamlWriterOptions
{
    /// <summary>
    /// Gets a shared default options instance.
    /// </summary>
    public static DscYamlWriterOptions Default { get; } = new();

    /// <summary>
    /// Gets the number of spaces per indentation level. Defaults to <c>2</c>.
    /// </summary>
    public int IndentSize { get; init; } = 2;

    /// <summary>
    /// Gets a value indicating whether to emit a leading <c>---</c> document start marker. Defaults to <see langword="false"/>.
    /// </summary>
    public bool EmitDocumentStart { get; init; }

    /// <summary>
    /// Gets a value indicating whether multiline strings should be emitted as YAML literal block scalars (<c>|</c> / <c>|-</c>). Defaults to <see langword="true"/>.
    /// </summary>
    public bool UseBlockScalarsForMultilineStrings { get; init; } = true;
}