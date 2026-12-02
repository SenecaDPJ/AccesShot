#if ACCESS_SHOT_GITHUB
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AccessShot;

/// <summary>
/// Local, offline activation for the GitHub standalone installer.
/// The private signing key never ships with the application.
/// </summary>
internal static class GitHubFreemiumLicense
{
	private const string PayloadPrefix = "ASGH1.FREEMIUM.";
	private const string LicenseFileName = "github-freemium.json";
	private const string PublicKeyBase64 = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEYk9YS1cabN6DlynXjpljDFvpbVptcNOC34HgEnCg8d4/znc7z3No/KdHd5GLykd09PSP/iRVBxJMaMdWKVXNZQ==";
	private static readonly object Sync = new();
	private static bool loaded;
	private static string installationId = string.Empty;
	private static string? activationCode;
	private static bool unlocked;

	private sealed class LicenseState
	{
		public string InstallationId { get; set; } = string.Empty;
		public string? Code { get; set; }
	}

	public static bool IsUnlocked
	{
		get
		{
			EnsureLoaded();
			lock (Sync) return unlocked;
		}
	}

	public static string InstallationId
	{
		get
		{
			EnsureLoaded();
			lock (Sync) return installationId;
		}
	}

	public static bool TryActivate(string code, out string failureReason)
	{
		EnsureLoaded();
		string normalized = (code ?? string.Empty).Trim();
		if (!TryVerify(normalized, out string codeInstallationId))
		{
			failureReason = "invalid";
			return false;
		}

		lock (Sync)
		{
			if (!string.Equals(codeInstallationId, installationId, StringComparison.Ordinal))
			{
				failureReason = "installation";
				return false;
			}
			try
			{
				WriteState(new LicenseState { InstallationId = installationId, Code = normalized });
				activationCode = normalized;
				unlocked = true;
				failureReason = string.Empty;
				return true;
			}
			catch
			{
				failureReason = "storage";
				return false;
			}
		}
	}

	private static void EnsureLoaded()
	{
		lock (Sync)
		{
			if (loaded) return;
			loaded = true;
			try
			{
				Directory.CreateDirectory(DataDirectory);
				LicenseState? saved = File.Exists(LicenseFile)
					? JsonSerializer.Deserialize<LicenseState>(File.ReadAllText(LicenseFile))
					: null;
				installationId = IsInstallationId(saved?.InstallationId) ? saved!.InstallationId.ToLowerInvariant() : CreateInstallationId();
				if (saved?.Code is not null && TryVerify(saved.Code, out string codeInstallationId)
					&& string.Equals(codeInstallationId, installationId, StringComparison.Ordinal))
				{
					activationCode = saved.Code.Trim();
					unlocked = true;
				}
				if (saved is null || !string.Equals(saved.InstallationId, installationId, StringComparison.Ordinal)
					|| (unlocked && !string.Equals(saved.Code, activationCode, StringComparison.Ordinal)))
					WriteState(new LicenseState { InstallationId = installationId, Code = activationCode });
			}
			catch
			{
				installationId = CreateInstallationId();
				activationCode = null;
				unlocked = false;
			}
		}
	}

	private static string DataDirectory => Environment.GetEnvironmentVariable("ACCESS_SHOT_DATA_DIR")
		?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AccessShot-5.0-Preview");

	private static string LicenseFile => Path.Combine(DataDirectory, LicenseFileName);

	private static string CreateInstallationId()
	{
		Span<byte> bytes = stackalloc byte[16];
		RandomNumberGenerator.Fill(bytes);
		return Convert.ToHexString(bytes).ToLowerInvariant();
	}

	private static bool IsInstallationId(string? value)
	{
		if (value is null || value.Length != 32) return false;
		foreach (char character in value)
			if (!Uri.IsHexDigit(character)) return false;
		return true;
	}

	private static bool TryVerify(string code, out string codeInstallationId)
	{
		codeInstallationId = string.Empty;
		string[] parts = code.Split('.', StringSplitOptions.None);
		if (parts.Length != 4 || parts[0] != "ASGH1" || parts[1] != "FREEMIUM" || !IsInstallationId(parts[2])) return false;
		byte[] signature;
		try
		{
			string base64 = parts[3].Replace('-', '+').Replace('_', '/');
			base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
			signature = Convert.FromBase64String(base64);
		}
		catch (FormatException) { return false; }
		if (signature.Length != 64) return false;
		try
		{
			using ECDsa verifier = ECDsa.Create();
			verifier.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKeyBase64), out _);
			string payload = string.Join('.', parts[0], parts[1], parts[2]);
			if (!verifier.VerifyData(Encoding.ASCII.GetBytes(payload), signature,
				HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation)) return false;
			codeInstallationId = parts[2];
			return true;
		}
		catch (CryptographicException) { return false; }
	}

	private static void WriteState(LicenseState state)
	{
		Directory.CreateDirectory(DataDirectory);
		string temporaryFile = LicenseFile + ".tmp-" + Guid.NewGuid().ToString("N");
		try
		{
			File.WriteAllText(temporaryFile, JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
			File.Move(temporaryFile, LicenseFile, overwrite: true);
		}
		finally
		{
			if (File.Exists(temporaryFile)) File.Delete(temporaryFile);
		}
	}
}
#endif
