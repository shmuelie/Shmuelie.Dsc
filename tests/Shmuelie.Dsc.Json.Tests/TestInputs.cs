namespace Shmuelie.Dsc.Json.Tests;

/// <summary>
/// Provides paths and content loaders for DSC JSON test fixtures and optional external samples.
/// </summary>
internal static class TestInputs
{
    /// <summary>
    /// Gets the optional directory containing external DSC sample files when <c>DSC_JSON_SAMPLE_DIRECTORY</c> is set.
    /// </summary>
    internal static string? ExternalSamplesDirectory => Environment.GetEnvironmentVariable("DSC_JSON_SAMPLE_DIRECTORY");

    /// <summary>
    /// Resolves the full path to a committed test fixture file under <c>Fixtures</c>.
    /// </summary>
    /// <param name="name">The fixture file name.</param>
    /// <returns>The full path to the fixture file.</returns>
    internal static string PathFor(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    /// <summary>
    /// Reads the entire contents of a committed test fixture file as UTF-8 text.
    /// </summary>
    /// <param name="name">The fixture file name.</param>
    /// <returns>The file contents.</returns>
    internal static string Read(string name) => File.ReadAllText(PathFor(name));
}