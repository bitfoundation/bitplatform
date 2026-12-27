using System;
using System.Collections.Generic;
using System.Linq;

namespace Bit.Butil;

internal class InternalNotificationOptions(NotificationOptions options)
{
    public string? badge { get; set; } = options.Badge;
    public string? body { get; set; } = options.Body;
    public object? data { get; set; } = options.Data;
    public string? dir { get; set; } = options.Dir switch
    {
        NotificationDirection.Ltr => "ltr",
        NotificationDirection.Rtl => "rtl",
        _ => "auto",
    };
    public string? icon { get; set; } = options.Icon;
    public string? image { get; set; } = options.Image;
    public string? lang { get; set; } = options.Lang;
    public bool? renotify { get; set; } = options.Renotify;
    public bool requireInteraction { get; set; } = options.RequireInteraction;
    public bool? silent { get; set; } = options.Silent;
    public string? tag { get; set; } = options.Tag;
    public long? timestamp { get; set; } = options.Timestamp;
    // The browser wraps a negative duration around to a huge one, as it does in Navigator.Vibrate.
    public List<object>? vibrate { get; set; } = options.Vibrate?.Select(duration => Math.Max(0, duration)).ToJsList();
    // Butil's own option: notification.ts takes it off the object before handing the rest to the browser.
    public bool focusOnClick { get; set; } = options.FocusOnClick;
}
