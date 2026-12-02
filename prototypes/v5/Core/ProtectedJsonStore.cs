using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AccessShot;

/// <summary>
/// Stores Microsoft Store configuration and backups as JSON envelopes protected
/// with Windows DPAPI for the current Windows user. Older plain JSON remains
/// importable and local legacy state is upgraded on first read.
/// </summary>
internal static class ProtectedJsonStore
{
	private const string EnvelopeMarker = "$accessShot";
	private const string EnvelopeFormat = "protected-json";
	private const int EnvelopeVersion = 1;
	private const uint CryptProtectUiForbidden = 0x1;
	private const string DataDescription = "AccesShot configuration";
	private static readonly byte[] OptionalEntropy = Encoding.UTF8.GetBytes("SenecaDPJ.AccesShot.Store.Configuration.v1");

	[StructLayout(LayoutKind.Sequential)]
	private struct DataBlob
	{
		public int Size;
		public IntPtr Data;
	}

	[DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool CryptProtectData(ref DataBlob input, string description, ref DataBlob entropy,
		IntPtr reserved, IntPtr prompt, uint flags, out DataBlob output);

	[DllImport("crypt32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool CryptUnprotectData(ref DataBlob input, IntPtr description, ref DataBlob entropy,
		IntPtr reserved, IntPtr prompt, uint flags, out DataBlob output);

	[DllImport("kernel32.dll", EntryPoint = "LocalFree", SetLastError = true)]
	private static extern IntPtr LocalFree(IntPtr memory);

	public static string ReadText(string path) => Decode(File.ReadAllText(path, Encoding.UTF8), out _);

	/// <summary>Reads a local settings file and encrypts it in place if it is legacy JSON.</summary>
	public static string ReadAndProtectLegacy(string path)
	{
		string raw = File.ReadAllText(path, Encoding.UTF8);
		string content = Decode(raw, out bool protectedContent);
		if (!protectedContent) WriteAtomically(path, content);
		return content;
	}

	/// <summary>Protects an existing local artifact without interpreting its contents.</summary>
	public static void ProtectExistingLegacy(string path)
	{
		if (File.Exists(path)) _ = ReadAndProtectLegacy(path);
	}

	/// <summary>Reads a selected backup, accepting either the protected format or legacy plain JSON.</summary>
	public static string ReadImportText(string path) => ReadText(path);

	public static void WriteAtomically(string path, string content)
	{
		string? directory = Path.GetDirectoryName(path);
		if (string.IsNullOrEmpty(directory)) throw new ArgumentException("The configuration path must include a directory.", nameof(path));
		Directory.CreateDirectory(directory);
		string temporaryPath = path + ".tmp";
		byte[] envelope = Encode(content);
		try
		{
			using (FileStream stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				stream.Write(envelope, 0, envelope.Length);
				stream.Flush(flushToDisk: true);
			}
			File.Move(temporaryPath, path, overwrite: true);
		}
		finally
		{
			CryptographicOperations.ZeroMemory(envelope);
		}
	}

	public static bool IsProtectedText(string text)
	{
		try
		{
			using JsonDocument document = JsonDocument.Parse(text);
			return document.RootElement.ValueKind == JsonValueKind.Object
				&& document.RootElement.TryGetProperty(EnvelopeMarker, out JsonElement marker)
				&& marker.ValueKind == JsonValueKind.String
				&& marker.GetString() == EnvelopeFormat;
		}
		catch (JsonException)
		{
			return false;
		}
	}

	private static byte[] Encode(string plaintext)
	{
		byte[] clearBytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetBytes(plaintext);
		byte[] encrypted;
		try { encrypted = Transform(clearBytes, protect: true); }
		finally { CryptographicOperations.ZeroMemory(clearBytes); }

		try
		{
			return JsonSerializer.SerializeToUtf8Bytes(new ProtectedEnvelope
			{
				Format = EnvelopeFormat,
				Version = EnvelopeVersion,
				Payload = Convert.ToBase64String(encrypted)
			});
		}
		finally { CryptographicOperations.ZeroMemory(encrypted); }
	}

	private static string Decode(string text, out bool protectedContent)
	{
		protectedContent = false;
		JsonDocument document;
		try { document = JsonDocument.Parse(text); }
		catch (JsonException exception)
		{
			if (text.Contains(EnvelopeMarker, StringComparison.Ordinal))
				throw new InvalidDataException("The protected AccesShot JSON envelope is damaged.", exception);
			return text;
		}

		using (document)
		{
			JsonElement root = document.RootElement;
			if (root.ValueKind != JsonValueKind.Object) return text;
			bool hasMarker = root.TryGetProperty(EnvelopeMarker, out JsonElement marker);
			bool hasEnvelopeFields = root.TryGetProperty("version", out _) && root.TryGetProperty("payload", out _);
			if (!hasMarker && !hasEnvelopeFields) return text;

			protectedContent = true;
			if (!hasMarker || marker.ValueKind != JsonValueKind.String || marker.GetString() != EnvelopeFormat)
				throw new InvalidDataException("The protected AccesShot JSON envelope marker is invalid.");
			if (!root.TryGetProperty("version", out JsonElement version)
				|| version.ValueKind != JsonValueKind.Number
				|| !version.TryGetInt32(out int parsedVersion)
				|| parsedVersion != EnvelopeVersion)
				throw new InvalidDataException("This protected AccesShot JSON version is not supported.");
			if (!root.TryGetProperty("payload", out JsonElement payload)
				|| payload.ValueKind != JsonValueKind.String)
				throw new InvalidDataException("The protected AccesShot JSON envelope has no payload.");

			byte[] encrypted;
			try { encrypted = Convert.FromBase64String(payload.GetString()!); }
			catch (FormatException exception) { throw new InvalidDataException("The protected AccesShot JSON payload is invalid.", exception); }
			byte[] clearBytes;
			try { clearBytes = Transform(encrypted, protect: false); }
			catch (Win32Exception exception)
			{
				throw new CryptographicException("This file can only be decrypted by the Windows user who protected it, normally on the same device.", exception);
			}
			finally { CryptographicOperations.ZeroMemory(encrypted); }

			try { return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(clearBytes); }
			catch (DecoderFallbackException exception) { throw new InvalidDataException("The protected AccesShot JSON payload is not valid UTF-8.", exception); }
			finally { CryptographicOperations.ZeroMemory(clearBytes); }
		}
	}

	private static byte[] Transform(byte[] inputBytes, bool protect)
	{
		IntPtr inputMemory = IntPtr.Zero;
		IntPtr entropyMemory = IntPtr.Zero;
		DataBlob output = default;
		try
		{
			inputMemory = Marshal.AllocHGlobal(inputBytes.Length);
			Marshal.Copy(inputBytes, 0, inputMemory, inputBytes.Length);
			entropyMemory = Marshal.AllocHGlobal(OptionalEntropy.Length);
			Marshal.Copy(OptionalEntropy, 0, entropyMemory, OptionalEntropy.Length);
			DataBlob input = new DataBlob { Size = inputBytes.Length, Data = inputMemory };
			DataBlob entropy = new DataBlob { Size = OptionalEntropy.Length, Data = entropyMemory };
			bool succeeded = protect
				? CryptProtectData(ref input, DataDescription, ref entropy, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output)
				: CryptUnprotectData(ref input, IntPtr.Zero, ref entropy, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output);
			if (!succeeded) throw new Win32Exception(Marshal.GetLastWin32Error());
			byte[] result = new byte[output.Size];
			if (output.Size > 0) Marshal.Copy(output.Data, result, 0, output.Size);
			return result;
		}
		finally
		{
			if (output.Data != IntPtr.Zero)
			{
				if (!protect && output.Size > 0) ClearUnmanaged(output.Data, output.Size);
				LocalFree(output.Data);
			}
			if (inputMemory != IntPtr.Zero)
			{
				ClearUnmanaged(inputMemory, inputBytes.Length);
				Marshal.FreeHGlobal(inputMemory);
			}
			if (entropyMemory != IntPtr.Zero) Marshal.FreeHGlobal(entropyMemory);
		}
	}

	private static void ClearUnmanaged(IntPtr memory, int length)
	{
		if (memory == IntPtr.Zero || length <= 0) return;
		byte[] zeros = new byte[length];
		Marshal.Copy(zeros, 0, memory, length);
		CryptographicOperations.ZeroMemory(zeros);
	}

	private sealed class ProtectedEnvelope
	{
		[System.Text.Json.Serialization.JsonPropertyName(EnvelopeMarker)]
		public string Format { get; set; } = EnvelopeFormat;
		[System.Text.Json.Serialization.JsonPropertyName("version")]
		public int Version { get; set; }
		[System.Text.Json.Serialization.JsonPropertyName("payload")]
		public string Payload { get; set; } = "";
	}
}
