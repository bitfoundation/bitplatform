namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// Deletes a test's temporary folder. On Windows a file in it can stay in use for a moment after the test released it:
/// a killed process's files (or a just-closed SQLite <c>-shm</c> mapping) are released asynchronously, and antivirus or
/// the indexer can briefly open a just-written file. Cleanup retries for up to five seconds and then leaves the folder in
/// the temp directory instead of failing a test that passed.
/// </summary>
public static class TestDirectory
{
    private const int Attempts = 100;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(50);

    public static void Delete(string directory)
    {
        for (var attempt = 1; !TryDelete(directory) && attempt < Attempts; attempt++)
        {
            Thread.Sleep(Pause);
        }
    }

    public static async Task DeleteAsync(string directory)
    {
        for (var attempt = 1; !TryDelete(directory) && attempt < Attempts; attempt++)
        {
            await Task.Delay(Pause);
        }
    }

    private static bool TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }

            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
