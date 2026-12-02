using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace AccessShot;

internal sealed class BrowserProfile
{
	public string BrowserId { get; }
	public string DirectoryId { get; }
	public string DisplayName { get; }

	internal BrowserProfile(string browserId, string directoryId, string displayName)
	{
		BrowserId = browserId;
		DirectoryId = directoryId;
		DisplayName = displayName;
	}

	public override string ToString() => $"{DisplayName} ({BrowserProfiles.GetBrowserName(BrowserId)})";
}

internal static class BrowserProfiles
{
    public static List<BrowserProfile> Discover() => new();

    public static void Open(string browserId, string directoryId, string url)
        => throw new InvalidOperationException("Browser profiles require Microsoft Store PRO.");

    internal static string GetBrowserName(string browserId) => browserId;
}
