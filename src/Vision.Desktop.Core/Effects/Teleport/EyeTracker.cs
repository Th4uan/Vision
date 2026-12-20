using OpenCvSharp;

namespace Vision.Desktop.Core.Effects.Teleport;

/// <summary>
/// Looks for eyes off the frame thread: <see cref="Search"/> hands a copy of the frame to a background search unless
/// one is still running, and <see cref="Found"/> holds the eyes it found last. The locator is created on the first
/// search, so a teleport style that is never used never loads the model.
/// </summary>
internal sealed class EyeTracker(Func<IEyeLocator?> createLocator) : IDisposable
{
    private readonly Lock _lock = new();
    private readonly Mat _frame = new();
    private IEyeLocator? _locator;
    private bool _created;
    private Task _search = Task.CompletedTask;
    private FaceEyes? _found;
    private int _version;

    /// <summary>The eyes the last successful search found, and how many searches have found eyes so far.</summary>
    public (FaceEyes? Eyes, int Version) Found
    {
        get { lock (_lock) return (_found, _version); }
    }

    /// <returns>Whether a search started: not while one is running, nor when there's no locator.</returns>
    public bool Search(Mat bgr)
    {
        if (!_search.IsCompleted || (_created && _locator is null)) return false;

        bgr.CopyTo(_frame);
        _search = Task.Run(Run);
        return true;
    }

    /// <summary>Drops what earlier searches found, e.g. when a new teleport starts and the person may have moved.</summary>
    public void Forget()
    {
        lock (_lock) _found = null;
    }

    /// <summary>Waits for the running search, if any.</summary>
    internal void Settle() => _search.Wait();

    private void Run()
    {
        FaceEyes? eyes = null;
        try
        {
            if (!_created)
            {
                _created = true;
                _locator = createLocator();
            }

            eyes = _locator?.Locate(_frame);
        }
        catch (OpenCVException)
        {
        }

        if (eyes is null) return;
        lock (_lock)
        {
            _found = eyes;
            _version++;
        }
    }

    public void Dispose()
    {
        _search.Wait();
        _locator?.Dispose();
        _frame.Dispose();
    }
}
