using System.Text;

namespace Bit.Bsync;

/// <summary>
/// Reads Server-Sent Events line by line as the HTML specification defines them (protocol §8): a blank line ends an event,
/// lines starting with a colon are comments, a field's value loses one leading space, and the <c>data</c> lines of one event
/// are joined with a line feed. An event without data is not dispatched; one without an <c>event</c> field is a
/// <c>message</c>. Fields other than <c>event</c> and <c>data</c> (<c>id</c>, <c>retry</c>) are ignored.
/// </summary>
internal sealed class BsyncServerSentEvents
{
    private readonly StringBuilder _data = new();
    private string? _event;
    private bool _hasData;

    /// <summary>Takes one line (without its line ending) and returns the event it completes, if any.</summary>
    public (string Event, string Data)? Read(string line)
    {
        if (line.Length == 0)
        {
            var completed = _hasData ? (_event is { Length: > 0 } kind ? kind : "message", _data.ToString()) : ((string, string)?)null;
            _data.Clear();
            _event = null;
            _hasData = false;
            return completed;
        }

        if (line[0] == ':')
        {
            return null;
        }

        var colon = line.IndexOf(':', StringComparison.Ordinal);
        var field = colon < 0 ? line : line[..colon];
        var value = colon < 0 ? "" : line[(colon + 1)..];
        if (value.StartsWith(' '))
        {
            value = value[1..];
        }

        switch (field)
        {
            case "event":
                _event = value;
                break;
            case "data":
                if (_hasData)
                {
                    _data.Append('\n');
                }

                _data.Append(value);
                _hasData = true;
                break;
        }

        return null;
    }
}
