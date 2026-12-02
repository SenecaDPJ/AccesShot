#if !STORE_MSIX
using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace AccessShot;

internal static class PortableLaunchMode
{
	private const string UninstallArgument = "--accessshot-uninstall";
	private const string UninstallRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AccesShot";
	private const string StorePackageName = "SenecaDPJ.AccesShot";
	private const string InstallMarkerName = ".accessshot-install";
	private const string InstallMarkerContents = "AccesShot portable per-user installation v1";
	private const int ErrorSuccess = 0;
	private const int ErrorInvalidData = 13;
	private const int ErrorInsufficientBuffer = 122;
	private const int AppModelErrorNoPackage = 15700;
	private static readonly string[] UserStateFiles = { "entries.json", "undo.json", "preferences.json", "language.json", "theme.json" };

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
	private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder? packageFullName);

	internal static bool ShouldExit(string[] args)
	{
		if (args.Any(argument => string.Equals(argument, UninstallArgument, StringComparison.OrdinalIgnoreCase)))
			return StartUninstall();

		if (!TryGetPackageState(out bool isPackaged, out int packageError))
		{
			ShowPackageDetectionError(packageError);
			return true;
		}

		if (isPackaged || IsInstalledCopy()) return false;

		DialogResult choice = MessageBox.Show(
			GetChoiceText(),
			"AccesShot",
			MessageBoxButtons.YesNoCancel,
			MessageBoxIcon.Question,
			MessageBoxDefaultButton.Button2);

		if (choice == DialogResult.No) return false;
		if (choice == DialogResult.Cancel) return true;
		return InstallAndRun();
	}

	private static string GetChoiceText()
	{
		if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("es", StringComparison.OrdinalIgnoreCase))
			return "¿Cómo quieres iniciar AccesShot?\r\n\r\nSí: instalar para este usuario.\r\nNo: ejecutar desde esta carpeta.\r\nCancelar: salir.\r\n\r\nLa instalación no requiere permisos de administrador y conserva tus datos.";

		return "How would you like to start AccesShot?\r\n\r\nYes: install for this user.\r\nNo: run from this folder.\r\nCancel: exit.\r\n\r\nInstallation does not require administrator permission and keeps your data.";
	}

	private static string GetInstallRoot()
	{
		string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		if (string.IsNullOrWhiteSpace(localAppData))
			throw new InvalidOperationException("Windows no devolvió la carpeta local de datos del usuario.");
		return Path.GetFullPath(Path.Combine(localAppData, "Programs", "AccessShot"));
	}

	private static bool IsManagedInstall(string installRoot)
	{
		string marker = Path.Combine(installRoot, InstallMarkerName);
		if (!File.Exists(marker) || (File.GetAttributes(marker) & FileAttributes.ReparsePoint) != 0) return false;
		try { return string.Equals(File.ReadAllText(marker), InstallMarkerContents, StringComparison.Ordinal); }
		catch { return false; }
	}

	private static bool IsInstalledCopy()
	{
		string installRoot = GetInstallRoot();
		if (!IsManagedInstall(installRoot)) return false;

		string expectedAppDirectory = Path.GetFullPath(Path.Combine(installRoot, "Aplicacion"));
		string? currentExecutable = GetCurrentExecutablePath();
		if (currentExecutable is null) return false;

		string? currentDirectory = Path.GetDirectoryName(currentExecutable);
		string currentName = Path.GetFileName(currentExecutable);
		bool knownApplicationHost = currentName.Equals("AccessShotCore.exe", StringComparison.OrdinalIgnoreCase)
			|| currentName.Equals("AccessShot.exe", StringComparison.OrdinalIgnoreCase);
		return knownApplicationHost
			&& currentDirectory is not null
			&& string.Equals(Path.GetFullPath(currentDirectory), expectedAppDirectory, StringComparison.OrdinalIgnoreCase);
	}

	private static string? GetCurrentExecutablePath()
	{
		string? executablePath = Environment.ProcessPath;
		if (string.IsNullOrWhiteSpace(executablePath))
		{
			using Process process = Process.GetCurrentProcess();
			executablePath = process.MainModule?.FileName;
		}

		return string.IsNullOrWhiteSpace(executablePath) ? null : Path.GetFullPath(executablePath);
	}

	private static bool TryGetPackageState(out bool isPackaged, out int errorCode)
	{
		int length = 0;
		int result = GetCurrentPackageFullName(ref length, null);
		if (result == AppModelErrorNoPackage)
		{
			isPackaged = false;
			errorCode = ErrorSuccess;
			return true;
		}

		if (result != ErrorInsufficientBuffer || length <= 0)
		{
			isPackaged = false;
			errorCode = result == ErrorSuccess ? ErrorInvalidData : result;
			return false;
		}

		StringBuilder packageFullName = new(length);
		result = GetCurrentPackageFullName(ref length, packageFullName);
		if (result != ErrorSuccess)
		{
			isPackaged = false;
			errorCode = result;
			return false;
		}

		string packageNamePrefix = StorePackageName + "_";
		isPackaged = packageFullName.ToString().StartsWith(packageNamePrefix, StringComparison.OrdinalIgnoreCase);
		errorCode = ErrorSuccess;
		return true;
	}

	private static void ShowPackageDetectionError(int errorCode)
	{
		string message = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("es", StringComparison.OrdinalIgnoreCase)
			? $"Windows no pudo determinar si AccesShot se inició como paquete (código {errorCode}). No se aplicaron cambios."
			: $"Windows could not determine whether AccesShot was started as a package (code {errorCode}). No changes were made.";
		MessageBox.Show(message, "AccesShot", MessageBoxButtons.OK, MessageBoxIcon.Error);
	}

	private static string GetPortableRoot()
	{
		string appDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory));
		if (!Path.GetFileName(appDirectory).Equals("Aplicacion", StringComparison.OrdinalIgnoreCase))
			throw new InvalidOperationException("La opción portable requiere la carpeta Aplicacion del paquete de AccesShot.");

		string root = Directory.GetParent(appDirectory)?.FullName
			?? throw new InvalidOperationException("No se encontró la carpeta raíz del paquete portable.");
		if (!File.Exists(Path.Combine(root, "AccessShot.exe")) || !File.Exists(Path.Combine(appDirectory, "AccessShot.exe")))
			throw new InvalidOperationException("El paquete está incompleto. Extrae el ZIP entero y conserva la carpeta Aplicacion junto a AccessShot.exe.");
		return root;
	}

	private static bool InstallAndRun()
	{
		string stageRoot = "";
		string backupRoot = "";
		bool installed = false;
		try
		{
#if ACCESS_SHOT_GITHUB
			string sourceExecutable = GetCurrentExecutablePath()
				?? throw new IOException("No se encontró el ejecutable de AccesShot.");
#else
			string sourceRoot = GetPortableRoot();
#endif
			string installRoot = GetInstallRoot();
#if !ACCESS_SHOT_GITHUB
			if (string.Equals(Path.TrimEndingDirectorySeparator(sourceRoot), Path.TrimEndingDirectorySeparator(installRoot), StringComparison.OrdinalIgnoreCase))
				return true;
#endif

			if (IsInstalledCopyRunning(installRoot))
				throw new InvalidOperationException("Cierra la copia instalada de AccesShot y vuelve a elegir Instalar para actualizarla.");

			string programsRoot = Path.GetDirectoryName(installRoot)!;
			Directory.CreateDirectory(programsRoot);
			stageRoot = Path.Combine(programsRoot, ".AccesShot-stage-" + Guid.NewGuid().ToString("N"));
			backupRoot = Path.Combine(programsRoot, ".AccesShot-backup-" + Guid.NewGuid().ToString("N"));
#if ACCESS_SHOT_GITHUB
			string stagedApp = Path.Combine(stageRoot, "Aplicacion");
			Directory.CreateDirectory(stagedApp);
			File.Copy(sourceExecutable, Path.Combine(stagedApp, "AccessShotCore.exe"));
#else
			CopyPortablePayload(sourceRoot, stageRoot);
#endif
			File.WriteAllText(Path.Combine(stageRoot, InstallMarkerName), InstallMarkerContents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

			if (Directory.Exists(installRoot))
			{
				if ((File.GetAttributes(installRoot) & FileAttributes.ReparsePoint) != 0)
					throw new IOException("La carpeta de instalación existente es un punto de reanálisis; no se reemplazó.");
				if (!IsManagedInstall(installRoot))
					throw new IOException("Ya existe una carpeta en el destino de instalación que no pertenece a AccesShot; no se modificó.");
				Directory.Move(installRoot, backupRoot);
			}

			try
			{
				Directory.Move(stageRoot, installRoot);
				stageRoot = "";
				installed = true;
			}
			catch
			{
				if (Directory.Exists(backupRoot) && !Directory.Exists(installRoot))
					Directory.Move(backupRoot, installRoot);
				throw;
			}

			if (Directory.Exists(backupRoot))
			{
				try { Directory.Delete(backupRoot, recursive: true); }
				catch { /* A previous version may remain as a recoverable backup. */ }
			}

			try { RegisterInstalledCopy(installRoot); }
			catch (Exception exception)
			{
				MessageBox.Show(
					$"La copia se instaló, pero no se pudieron completar los accesos del menú Inicio o la entrada de desinstalación.\r\n\r\n{exception.Message}",
					"AccesShot",
					MessageBoxButtons.OK,
					MessageBoxIcon.Warning);
			}

#if ACCESS_SHOT_GITHUB
			string launcher = Path.Combine(installRoot, "Aplicacion", "AccessShotCore.exe");
#else
			string launcher = Path.Combine(installRoot, "AccessShot.exe");
#endif
			Process.Start(new ProcessStartInfo(launcher) { WorkingDirectory = installRoot, UseShellExecute = true });
			return true;
		}
		catch (Exception exception)
		{
			string fallback = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("es", StringComparison.OrdinalIgnoreCase)
				? "No se pudo instalar AccesShot. Se abrirá desde la carpeta actual."
				: "AccesShot could not be installed. It will run from the current folder.";
			MessageBox.Show($"{fallback}\r\n\r\n{exception.Message}", "AccesShot", MessageBoxButtons.OK, MessageBoxIcon.Error);
			return false;
		}
		finally
		{
			if (!string.IsNullOrEmpty(stageRoot) && Directory.Exists(stageRoot))
			{
				try { Directory.Delete(stageRoot, recursive: true); } catch { }
			}
		}
	}

	private static bool IsInstalledCopyRunning(string installRoot)
	{
		foreach (Process process in Process.GetProcessesByName("AccessShot"))
		{
			try
			{
				string? executable = process.MainModule?.FileName;
				if (executable is not null && IsUnderDirectory(executable, installRoot)) return true;
			}
			catch { /* A process that cannot be inspected is not treated as this installation. */ }
			finally { process.Dispose(); }
		}
		return false;
	}

	private static bool IsUnderDirectory(string filePath, string directory)
	{
		string prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)) + Path.DirectorySeparatorChar;
		return Path.GetFullPath(filePath).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
	}

	private static void CopyPortablePayload(string sourceRoot, string destinationRoot)
	{
		Directory.CreateDirectory(destinationRoot);
		CopyRequiredFile(Path.Combine(sourceRoot, "AccessShot.exe"), Path.Combine(destinationRoot, "AccessShot.exe"));
		CopyRequiredDirectory(Path.Combine(sourceRoot, "Aplicacion"), Path.Combine(destinationRoot, "Aplicacion"));
		CopyOptionalFile(Path.Combine(sourceRoot, "LICENSE"), Path.Combine(destinationRoot, "LICENSE"));
		CopyOptionalFile(Path.Combine(sourceRoot, "THIRD_PARTY_NOTICES.md"), Path.Combine(destinationRoot, "THIRD_PARTY_NOTICES.md"));
		CopyOptionalDirectory(Path.Combine(sourceRoot, "licenses"), Path.Combine(destinationRoot, "licenses"));
	}

	private static void CopyRequiredFile(string source, string destination)
	{
		if (!File.Exists(source)) throw new FileNotFoundException("Falta un archivo requerido del paquete portable.", source);
		Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
		File.Copy(source, destination, overwrite: false);
	}

	private static void CopyOptionalFile(string source, string destination)
	{
		if (File.Exists(source)) CopyRequiredFile(source, destination);
	}

	private static void CopyRequiredDirectory(string source, string destination)
	{
		if (!Directory.Exists(source)) throw new DirectoryNotFoundException("Falta la carpeta Aplicacion del paquete portable.");
		CopyDirectory(source, destination);
	}

	private static void CopyOptionalDirectory(string source, string destination)
	{
		if (Directory.Exists(source)) CopyDirectory(source, destination);
	}

	private static void CopyDirectory(string source, string destination)
	{
		if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) return;
		Directory.CreateDirectory(destination);
		foreach (string file in Directory.EnumerateFiles(source))
		{
			string name = Path.GetFileName(file);
			if (UserStateFiles.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
			if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
			File.Copy(file, Path.Combine(destination, name), overwrite: false);
		}
		foreach (string directory in Directory.EnumerateDirectories(source))
		{
			if (Path.GetFileName(directory).StartsWith(".", StringComparison.Ordinal)) continue;
			CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
		}
	}

	private static void RegisterInstalledCopy(string installRoot)
	{
		string appDirectory = Path.Combine(installRoot, "Aplicacion");
		string uninstallExecutable = Path.Combine(appDirectory, "AccessShotCore.exe");
		if (!File.Exists(uninstallExecutable))
			throw new FileNotFoundException("Falta el ejecutable del núcleo para registrar la desinstalación.", uninstallExecutable);
#if ACCESS_SHOT_GITHUB
		string launcher = uninstallExecutable;
#else
		string launcher = Path.Combine(installRoot, "AccessShot.exe");
#endif
		string iconAsset = Path.Combine(appDirectory, "assets", "AccessShot.ico");
		string icon = File.Exists(iconAsset) ? iconAsset : uninstallExecutable;
		string version = FileVersionInfo.GetVersionInfo(uninstallExecutable).FileVersion ?? "";
		if (File.Exists(iconAsset) && Version.TryParse(version, out _))
		{
			string versionedIcon = Path.Combine(Path.GetDirectoryName(iconAsset)!, $"AccessShot-shell-{version}.ico");
			File.Copy(iconAsset, versionedIcon, overwrite: true);
			icon = versionedIcon;
		}
		string startMenuGroup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "AccesShot");
		if (Directory.Exists(startMenuGroup) && (File.GetAttributes(startMenuGroup) & FileAttributes.ReparsePoint) != 0)
			throw new IOException("La carpeta del menú Inicio es un punto de reanálisis; no se modificó.");
		Directory.CreateDirectory(startMenuGroup);
		CreateShortcut(Path.Combine(startMenuGroup, "AccesShot.lnk"), launcher, installRoot, icon, "");

		string uninstallerScript = Path.Combine(installRoot, "Uninstall-AccesShot.ps1");
		File.WriteAllText(uninstallerScript, CreateUninstallerScript(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		string uninstallShortcutName = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("es", StringComparison.OrdinalIgnoreCase)
			? "Desinstalar AccesShot.lnk"
			: "Uninstall AccesShot.lnk";
		CreateShortcut(Path.Combine(startMenuGroup, uninstallShortcutName), uninstallExecutable, appDirectory, icon, UninstallArgument);

		using RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegistryPath, writable: true)
			?? throw new IOException("No se pudo crear la entrada de desinstalación del usuario.");
		key.SetValue("DisplayName", "AccesShot");
		key.SetValue("DisplayVersion", version);
		key.SetValue("Publisher", "SenecaDPJ");
		key.SetValue("InstallLocation", installRoot);
		key.SetValue("DisplayIcon", icon);
		key.SetValue("UninstallString", $"\"{uninstallExecutable}\" {UninstallArgument}");
		key.SetValue("NoModify", 1, RegistryValueKind.DWord);
		key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
		if (!File.Exists(iconAsset)) return;
		foreach (string previousIcon in Directory.EnumerateFiles(Path.GetDirectoryName(iconAsset)!, "AccessShot-shell-*.ico"))
		{
			if (!string.Equals(Path.GetFullPath(previousIcon), Path.GetFullPath(icon), StringComparison.OrdinalIgnoreCase))
				File.Delete(previousIcon);
		}
	}

	private static void CreateShortcut(string linkPath, string targetPath, string workingDirectory, string iconPath, string arguments)
	{
		Type shellType = Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!;
		object shell = Activator.CreateInstance(shellType)!;
		object? shortcut = null;
		try
		{
			shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
			Type shortcutType = shortcut!.GetType();
			SetComProperty(shortcutType, shortcut, "TargetPath", targetPath);
			SetComProperty(shortcutType, shortcut, "WorkingDirectory", workingDirectory);
			SetComProperty(shortcutType, shortcut, "IconLocation", iconPath + ",0");
			SetComProperty(shortcutType, shortcut, "Arguments", arguments);
			shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, Array.Empty<object>());
		}
		finally
		{
			if (shortcut is not null && Marshal.IsComObject(shortcut)) Marshal.FinalReleaseComObject(shortcut);
			if (Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
		}
	}

	private static void SetComProperty(Type type, object target, string propertyName, object value) =>
		type.InvokeMember(propertyName, BindingFlags.SetProperty, null, target, new[] { value });

	private static string CreateUninstallerScript()
	{
		return """
param([Parameter(Mandatory = $true)][int]$AppProcessId)
$ErrorActionPreference = 'Stop'
$expectedRoot = [IO.Path]::GetFullPath((Join-Path (Join-Path $env:LOCALAPPDATA 'Programs') 'AccessShot'))
$installRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSCommandPath))
if (-not [string]::Equals($installRoot, $expectedRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected AccesShot install path.' }
$installAttributes = [IO.File]::GetAttributes($installRoot)
if (($installAttributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'Refusing to remove a reparse-point install directory.' }
$markerPath = Join-Path $installRoot '.accessshot-install'
if (-not [IO.File]::Exists($markerPath) -or [IO.File]::ReadAllText($markerPath) -cne 'AccesShot portable per-user installation v1') { throw 'Refusing to remove an unowned installation directory.' }
$reparseEntries = @(Get-ChildItem -LiteralPath $installRoot -Force -Recurse -ErrorAction Stop | Where-Object { ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 })
if ($reparseEntries.Count -gt 0) { throw 'Refusing to remove an installation containing reparse points.' }
$startMenuGroup = Join-Path (Join-Path (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu') 'Programs') 'AccesShot'
$temporaryScript = Join-Path $env:TEMP ('AccesShot-uninstall-' + [guid]::NewGuid().ToString('N') + '.ps1')
$logPath = [IO.Path]::ChangeExtension($temporaryScript, '.log')
$runningPowerShellPid = $PID
$installLiteral = $installRoot.Replace("'", "''")
$shortcutLiteral = $startMenuGroup.Replace("'", "''")
$logLiteral = $logPath.Replace("'", "''")
$helper = @"
`$ErrorActionPreference = 'Stop'
try {
    foreach (`$processId in @($runningPowerShellPid, $appProcessId)) {
        if (Get-Process -Id `$processId -ErrorAction SilentlyContinue) { Wait-Process -Id `$processId }
    }
    if (Test-Path -LiteralPath '$shortcutLiteral' -PathType Container) {
        `$shortcutAttributes = [IO.File]::GetAttributes('$shortcutLiteral')
        if ((`$shortcutAttributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'Refusing to remove a reparse-point Start Menu directory.' }
        foreach (`$name in @('AccesShot.lnk', 'Uninstall AccesShot.lnk', 'Desinstalar AccesShot.lnk')) {
            `$shortcutPath = Join-Path '$shortcutLiteral' `$name
            if (Test-Path -LiteralPath `$shortcutPath -PathType Leaf) { Remove-Item -LiteralPath `$shortcutPath -Force }
        }
        if (@(Get-ChildItem -LiteralPath '$shortcutLiteral' -Force).Count -eq 0) {
            Remove-Item -LiteralPath '$shortcutLiteral' -Force
        }
    }
    Remove-Item -LiteralPath '$installLiteral' -Recurse -Force
    if (Test-Path -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AccesShot') {
        Remove-Item -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AccesShot' -Recurse -Force
    }
    [IO.File]::WriteAllText('$logLiteral', 'AccesShot uninstall completed.' + [Environment]::NewLine, [Text.UTF8Encoding]::new(`$false))
    Remove-Item -LiteralPath `$PSCommandPath -Force
} catch {
    [IO.File]::WriteAllText('$logLiteral', `$_.Exception.ToString() + [Environment]::NewLine, [Text.UTF8Encoding]::new(`$false))
}
"@
[IO.File]::WriteAllText($temporaryScript, $helper, [Text.UTF8Encoding]::new($false))
$powerShell = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$startInfo = [Diagnostics.ProcessStartInfo]::new($powerShell)
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
$startInfo.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
$startInfo.Arguments = '-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + $temporaryScript + '"'
[Diagnostics.Process]::Start($startInfo) | Out-Null
""";
	}

	private static bool StartUninstall()
	{
		if (!TryGetPackageState(out bool isPackaged, out int packageError))
		{
			ShowPackageDetectionError(packageError);
			return true;
		}

		if (isPackaged)
		{
			string packagedMessage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("es", StringComparison.OrdinalIgnoreCase)
				? "Esta copia se administra como paquete de Windows. Desinstálala desde Configuración o Microsoft Store."
				: "This copy is managed as a Windows package. Uninstall it from Settings or Microsoft Store.";
			MessageBox.Show(packagedMessage, "AccesShot", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return true;
		}

		string installRoot;
		string? currentExecutable;
		bool isInstalledCopy;
		try
		{
			installRoot = GetInstallRoot();
			currentExecutable = GetCurrentExecutablePath();
			isInstalledCopy = IsInstalledCopy();
		}
		catch (Exception exception)
		{
			MessageBox.Show($"No se pudo comprobar la instalación de AccesShot.\r\n\r\n{exception.Message}", "AccesShot", MessageBoxButtons.OK, MessageBoxIcon.Error);
			return true;
		}

		if (!isInstalledCopy)
		{
			string expectedExecutable = Path.Combine(installRoot, "Aplicacion", "AccessShotCore.exe");
			string actualExecutable = currentExecutable ?? "(desconocido)";
			string mismatchMessage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("es", StringComparison.OrdinalIgnoreCase)
				? $"No se encontró una instalación válida para esta cuenta.\r\n\r\nEjecutable actual: {actualExecutable}\r\nSe esperaba: {expectedExecutable}\r\n\r\nNo se ha cambiado ningún archivo."
				: $"A valid installation for this account was not found.\r\n\r\nCurrent executable: {actualExecutable}\r\nExpected: {expectedExecutable}\r\n\r\nNo files were changed.";
			MessageBox.Show(mismatchMessage, "AccesShot", MessageBoxButtons.OK, MessageBoxIcon.Information);
			return true;
		}

		string prompt = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("es", StringComparison.OrdinalIgnoreCase)
			? "¿Quieres quitar la copia instalada de AccesShot? Tus datos de %APPDATA%\\AccessShot se conservarán."
			: "Do you want to remove the installed copy of AccesShot? Your %APPDATA%\\AccessShot data will be kept.";
		if (MessageBox.Show(prompt, "AccesShot", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
			return true;

		try
		{
			string script = Path.Combine(GetInstallRoot(), "Uninstall-AccesShot.ps1");
			ProcessStartInfo startInfo = new(GetWindowsPowerShellPath())
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				WindowStyle = ProcessWindowStyle.Hidden
			};
			startInfo.ArgumentList.Add("-NoLogo");
			startInfo.ArgumentList.Add("-NoProfile");
			startInfo.ArgumentList.Add("-NonInteractive");
			// Limit the policy override to this child process; never alter user or machine policy.
			startInfo.ArgumentList.Add("-ExecutionPolicy");
			startInfo.ArgumentList.Add("Bypass");
			startInfo.ArgumentList.Add("-File");
			startInfo.ArgumentList.Add(script);
			startInfo.ArgumentList.Add("-AppProcessId");
			startInfo.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
			_ = Process.Start(startInfo) ?? throw new InvalidOperationException("No se pudo iniciar el desinstalador.");
			return true;
		}
		catch (Exception exception)
		{
			MessageBox.Show($"No se pudo iniciar la desinstalación.\r\n\r\n{exception.Message}", "AccesShot", MessageBoxButtons.OK, MessageBoxIcon.Error);
			return true;
		}
	}

	private static string GetWindowsPowerShellPath() => Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.Windows),
		"System32",
		"WindowsPowerShell",
		"v1.0",
		"powershell.exe");
}
#endif
