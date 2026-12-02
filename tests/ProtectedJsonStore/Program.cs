using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AccessShot;

static void Require(bool condition, string message)
{
	if (!condition) throw new InvalidOperationException(message);
}

static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

string root = Path.Combine(Path.GetTempPath(), "AccesShot-ProtectedJsonStore-" + Guid.NewGuid().ToString("N"));
string free = Path.Combine(root, "Free");
string freemium = Path.Combine(root, "Freemium");
string pro = Path.Combine(root, "Pro");
string backups = Path.Combine(root, "Backups");
Directory.CreateDirectory(free);
Directory.CreateDirectory(freemium);
Directory.CreateDirectory(pro);
Directory.CreateDirectory(backups);

try
{
	const string before = "[{\"Id\":\"before\",\"Kind\":0,\"Title\":\"Private shortcut name\",\"Target\":\"C:\\\\Private\\\\report.xlsx\",\"X\":10,\"Y\":20,\"Width\":160,\"Height\":78}]";
	const string after = "[{\"Id\":\"after\",\"Kind\":1,\"Title\":\"Private URL\",\"Target\":\"https://example.invalid/private\",\"BrowserId\":\"profile-secret\",\"X\":25,\"Y\":35,\"Width\":180,\"Height\":80}]";
	string freeState = Path.Combine(free, "entries.json");
	ProtectedJsonStore.WriteAtomically(freeState, before);
	string storedFree = File.ReadAllText(freeState);
	Require(ProtectedJsonStore.IsProtectedText(storedFree), "New configuration was not stored in a protected JSON envelope.");
	Require(!storedFree.Contains("Private shortcut name", StringComparison.Ordinal), "The name remains visible in the stored envelope.");
	Require(ProtectedJsonStore.ReadText(freeState) == before, "Saved configuration did not round-trip.");
	Require(!File.Exists(freeState + ".tmp"), "Atomic write left an unexpected temporary file.");

	// Exercise the same protected payload/hash recovery path used by MainForm undo.
	string undoPath = Path.Combine(free, "undo.json");
	string undoRecord = JsonSerializer.Serialize(new { Payload = before, ResultHash = Hash(after) });
	ProtectedJsonStore.WriteAtomically(undoPath, undoRecord);
	string recoveredRecord = ProtectedJsonStore.ReadAndProtectLegacy(undoPath);
	using (JsonDocument undo = JsonDocument.Parse(recoveredRecord))
	{
		Require(undo.RootElement.GetProperty("ResultHash").GetString() == Hash(after), "Undo result hash was not preserved.");
		string restored = undo.RootElement.GetProperty("Payload").GetString()!;
		ProtectedJsonStore.WriteAtomically(freeState, restored);
		Require(ProtectedJsonStore.ReadText(freeState) == before, "Undo did not restore the previous configuration.");
	}

	// A new backup is protected and can be restored by each Store edition under this Windows user.
	string newBackup = Path.Combine(backups, "AccesShot-config-protected.json");
	ProtectedJsonStore.WriteAtomically(newBackup, after);
	string protectedBackup = File.ReadAllText(newBackup);
	Require(ProtectedJsonStore.IsProtectedText(protectedBackup), "New backup is not protected.");
	Require(!protectedBackup.Contains("profile-secret", StringComparison.Ordinal), "The browser profile identifier remains visible in the backup.");
	foreach (string editionDirectory in new[] { freemium, pro })
	{
		string destination = Path.Combine(editionDirectory, "entries.json");
		ProtectedJsonStore.WriteAtomically(destination, ProtectedJsonStore.ReadImportText(newBackup));
		Require(ProtectedJsonStore.ReadText(destination) == after, "Protected backup did not restore across Store edition folders.");
	}

	// Legacy JSON import remains read-only at source and is protected in the destination.
	string legacyBackup = Path.Combine(backups, "AccesShot-config-legacy.json");
	File.WriteAllText(legacyBackup, before, new UTF8Encoding(false));
	Require(ProtectedJsonStore.ReadImportText(legacyBackup) == before, "Legacy JSON backup could not be imported.");
	Require(File.ReadAllText(legacyBackup) == before, "Import unexpectedly rewrote the user's legacy backup.");
	string legacyRestore = Path.Combine(freemium, "legacy-restored.json");
	ProtectedJsonStore.WriteAtomically(legacyRestore, ProtectedJsonStore.ReadImportText(legacyBackup));
	Require(ProtectedJsonStore.IsProtectedText(File.ReadAllText(legacyRestore)), "Legacy import was not protected in destination storage.");
	Require(ProtectedJsonStore.ReadText(legacyRestore) == before, "Legacy import did not round-trip after restoration.");

	// Existing plaintext local state and crash sidecars are upgraded without data loss.
	string legacyState = Path.Combine(freemium, "entries.json");
	File.WriteAllText(legacyState, before, new UTF8Encoding(false));
	Require(ProtectedJsonStore.ReadAndProtectLegacy(legacyState) == before, "Legacy local state changed while loading.");
	Require(ProtectedJsonStore.IsProtectedText(File.ReadAllText(legacyState)), "Legacy local state was not upgraded in place.");
	string staleTemp = Path.Combine(freemium, "entries.json.tmp");
	File.WriteAllText(staleTemp, after, new UTF8Encoding(false));
	ProtectedJsonStore.ProtectExistingLegacy(staleTemp);
	Require(ProtectedJsonStore.IsProtectedText(File.ReadAllText(staleTemp)), "Legacy crash sidecar was left in plaintext.");
	Require(ProtectedJsonStore.ReadText(staleTemp) == after, "Crash sidecar changed while being protected.");

	// Corrupted ciphertext must fail closed instead of being interpreted as legacy JSON.
	using (JsonDocument envelope = JsonDocument.Parse(protectedBackup))
	{
		string encrypted = envelope.RootElement.GetProperty("payload").GetString()!;
		byte[] bytes = Convert.FromBase64String(encrypted);
		bytes[bytes.Length / 2] ^= 0x40;
		using MemoryStream modified = new();
		using (Utf8JsonWriter writer = new(modified))
		{
			writer.WriteStartObject();
			writer.WriteString("$accessShot", "protected-json");
			writer.WriteNumber("version", 1);
			writer.WriteBase64String("payload", bytes);
			writer.WriteEndObject();
		}
		string tampered = Encoding.UTF8.GetString(modified.ToArray());
		try
		{
			_ = ProtectedJsonStore.ReadImportText(WriteTemporary(tampered, root));
			throw new InvalidOperationException("Modified protected data was accepted.");
		}
		catch (CryptographicException) { }
		CryptographicOperations.ZeroMemory(bytes);
	}
	string invalidMarker = protectedBackup.Replace("protected-json", "protected-json-corrupt", StringComparison.Ordinal);
	try
	{
		_ = ProtectedJsonStore.ReadImportText(WriteTemporary(invalidMarker, root));
		throw new InvalidOperationException("A damaged protected envelope marker was accepted as legacy JSON.");
	}
	catch (InvalidDataException) { }
	string missingMarker = protectedBackup.Replace("\"$accessShot\":\"protected-json\",", "", StringComparison.Ordinal);
	try
	{
		_ = ProtectedJsonStore.ReadImportText(WriteTemporary(missingMarker, root));
		throw new InvalidOperationException("A protected envelope with its marker removed was accepted as legacy JSON.");
	}
	catch (InvalidDataException) { }

	Console.WriteLine("PASS: protected save/read, undo recovery, Free→Freemium/Pro restore, legacy JSON import/migration, protected temp files, and tamper rejection.");
}
finally
{
	try { Directory.Delete(root, recursive: true); } catch { }
}

static string WriteTemporary(string content, string directory)
{
	string path = Path.Combine(directory, "tampered.json");
	File.WriteAllText(path, content, new UTF8Encoding(false));
	return path;
}
