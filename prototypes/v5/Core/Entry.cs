using System;
using System.Drawing;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AccessShot;

internal sealed class Entry
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public EntryKind Kind { get; set; }

	public string Title { get; set; } = "";

	public string Target { get; set; } = "";

	// Optional browser profile for URL shortcuts; null keeps the system default browser behavior.
	public string? BrowserId { get; set; }

	public string? BrowserProfileDirectory { get; set; }

	public int X { get; set; }

	public int Y { get; set; }

	public int Width { get; set; } = 160;

	public int Height { get; set; } = 78;

	public int FontSize { get; set; } = 20;

	public int Orientation { get; set; }

	public int Background { get; set; } = Color.FromArgb(45, 60, 82).ToArgb();

	public int Foreground { get; set; } = Color.White.ToArgb();

	// Preserve fields written by newer editions when a FREE build edits basic data.
	[JsonExtensionData]
	public Dictionary<string, JsonElement>? AdditionalData { get; set; }
}
