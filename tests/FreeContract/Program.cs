using System.Collections;
using System.Drawing;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;

internal static class Program
{
	private static int checks;

	[STAThread]
	private static void Main()
	{
		string tempRoot = Path.GetFullPath(Path.GetTempPath());
		string dataDirectory = Path.GetFullPath(Path.Combine(tempRoot, "AccessShot-FreeContract-" + Guid.NewGuid().ToString("N")));
		string rootPrefix = tempRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
		if (!dataDirectory.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
			throw new InvalidOperationException("Test data path escaped the temporary directory.");
		Directory.CreateDirectory(dataDirectory);
		string previousDataDirectory = Environment.GetEnvironmentVariable("ACCESS_SHOT_DATA_DIR") ?? string.Empty;
		Environment.SetEnvironmentVariable("ACCESS_SHOT_DATA_DIR", dataDirectory);
		Form? form = null;
		try
		{
			string displayPreferences = "{\"ShootModeState\":2,\"NeoMode\":true,\"NeoInk\":-16711936,\"AllScreensMode\":true,\"ToolbarPosition\":0,\"ToolbarFolded\":true,\"ToolbarCreateOpen\":true,\"ToolbarModesOpen\":true,\"ToolbarOptionsOpen\":true,\"FuturePremiumPreference\":{\"keep\":true}}";
			File.WriteAllText(Path.Combine(dataDirectory, "display-modes.json"), displayPreferences);
			File.WriteAllText(Path.Combine(dataDirectory, "entries.json"), CreateEntryJson());

			Assembly assembly = Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "AccessShotCore.dll"));
			Type formType = assembly.GetType("AccessShot.MainForm", throwOnError: true)!;
			CheckPolicy(assembly);

			form = (Form)Activator.CreateInstance(formType, nonPublic: true)!;
			Check(!GetBoolField(formType, form, "neoMode"), "saved NEO state is not effective in FREE");
			Check(GetIntField(formType, form, "shootModeState") == 0, "saved SHOOT state is not effective in FREE");
			Check(!GetBoolField(formType, form, "allScreensMode"), "saved extended desktop is not effective in FREE");
			Check(GetIntField(formType, form, "layoutMode") == 1, "saved side position is not effective in FREE");
			Check(!GetBoolField(formType, form, "panelFolded")
				&& !GetBoolField(formType, form, "createOpen")
				&& !GetBoolField(formType, form, "modesOpen")
				&& !GetBoolField(formType, form, "optionsOpen"), "saved folding states are not effective in FREE");

			form.Opacity = 0;
			form.ShowInTaskbar = false;
			form.Show();
			Application.DoEvents();
			foreach (string name in new[] { "layoutSelector", "screenModeButton", "panelFold" })
			{
				Control control = (Control)GetField(formType, form, name)!;
				Check(control.Visible && control.Enabled && !string.IsNullOrEmpty(control.AccessibleDescription),
					$"FREE exposes an upgrade notice on {name}");
			}
			CheckFreeOptionButtons(formType, form);

			IList entries = (IList)GetField(formType, form, "entries")!;
			object entry = entries[0]!;
			Type entryType = entry.GetType();
			MethodInfo showMenu = formType.GetMethod("ShowEntryActionMenu", BindingFlags.Instance | BindingFlags.NonPublic)!;
			bool menuValid = ProbeModal(form, () => showMenu.Invoke(form, new object[] { entry, form, new Point(20, 20) }), modal =>
			{
				string[] sections = modal.Controls.OfType<Panel>()
					.Select(section => section.Controls.OfType<Label>().FirstOrDefault()?.Text ?? string.Empty)
					.ToArray();
				string[] actions = modal.Controls.OfType<Panel>()
					.SelectMany(section => section.Controls.OfType<Button>())
					.Select(button => button.Text)
					.ToArray();
				return sections.Contains("ACCESO") && sections.Contains("TAMAÑO")
					&& actions.Contains("Editar")
					&& actions.Contains("Eliminar")
					&& actions.Contains("Tamaño del elemento…")
					&& actions.Contains("Color de fondo");
			}, title => title.Text.StartsWith("Opciones de ", StringComparison.Ordinal));
			Check(menuValid, "FREE context menu includes basic edit/delete/resize and excludes advanced tools");

			MethodInfo processCmdKey = formType.GetMethod("ProcessCmdKey", BindingFlags.Instance | BindingFlags.NonPublic)!;
			bool optionsShortcutHandled = false;
			bool optionsDialogShown = ProbeModal(form, () =>
				optionsShortcutHandled = (bool)processCmdKey.Invoke(form, new object[] { new Message(), Keys.Control | Keys.O })!,
			modal => modal.Controls.OfType<Button>().Any(button => button.Text == "Crear copia ahora")
				&& modal.Controls.OfType<Button>().Any(button => button.Text == "Restaurar una copia…"),
			modal => modal.Text == "Opciones de AccesShot");
			Check(optionsShortcutHandled && optionsDialogShown, "Ctrl+O opens the standard options dialog in FREE");

			Type browserProfilesType = assembly.GetType("AccessShot.BrowserProfiles", throwOnError: true)!;
			ICollection profiles = (ICollection)browserProfilesType.GetMethod("Discover")!.Invoke(null, null)!;
			Check(profiles.Count == 0, "profile discovery is blocked in FREE");
			try
			{
				browserProfilesType.GetMethod("Open")!.Invoke(null, new object[] { "chrome", "Profile 2", "https://example.invalid" });
				throw new Exception("Browser profile launch was not blocked.");
			}
			catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException)
			{
				Check(true, "direct browser profile launch remains blocked");
			}

			entryType.GetProperty("Title")!.SetValue(entry, "Edited in FREE");
			bool saveResult = false;
			using (System.Windows.Forms.Timer closeUnexpectedDialogs = new() { Interval = 100 })
			{
				closeUnexpectedDialogs.Tick += (_, _) =>
				{
					foreach (Form openForm in Application.OpenForms.Cast<Form>().Where(openForm => openForm != form).ToArray()) openForm.Close();
				};
				closeUnexpectedDialogs.Start();
				saveResult = (bool)Invoke(formType, form, "Save")!;
				closeUnexpectedDialogs.Stop();
			}
			Check(saveResult, "basic entry save succeeds");
			JsonObject savedEntry = (JsonObject)JsonNode.Parse(ReadStore(assembly, Path.Combine(dataDirectory, "entries.json")))![0]!;
			Check(savedEntry["Title"]!.GetValue<string>() == "Edited in FREE", "basic title edit is saved");
			Check(savedEntry["BrowserId"]!.GetValue<string>() == "chrome"
				&& savedEntry["BrowserProfileDirectory"]!.GetValue<string>() == "Profile 2", "premium browser profile fields are preserved");
			Check(savedEntry["Orientation"]!.GetValue<int>() == 90
				&& savedEntry["FontSize"]!.GetValue<int>() == 36, "advanced geometry and typography are preserved");
			Check(savedEntry["FuturePremiumObject"]?["keep"]?.GetValue<bool>() == true, "unknown future object data is preserved");
			Check(savedEntry["__AccessShotStyle"]?["ThemeColors"]!.GetValue<bool>() == false
				&& savedEntry["__AccessShotStyle"]?["HoverBackground"]!.GetValue<int>() == Color.SteelBlue.ToArgb(), "style metadata is preserved");
			Check(ReadStore(assembly, Path.Combine(dataDirectory, "display-modes.json")) == displayPreferences,
				"display preferences remain byte-for-byte unchanged after a FREE save");

			form.Close();
			form.Dispose();
			form = null;
			Check(ReadStore(assembly, Path.Combine(dataDirectory, "display-modes.json")) == displayPreferences,
				"closing FREE leaves premium display preferences unchanged");
			Console.WriteLine($"PASS: {checks} FREE capability, UI, data-preservation, and profile-gate checks.");
		}
		finally
		{
			if (form != null) { form.Close(); form.Dispose(); }
			Environment.SetEnvironmentVariable("ACCESS_SHOT_DATA_DIR", previousDataDirectory);
			if (Directory.Exists(dataDirectory)) Directory.Delete(dataDirectory, recursive: true);
		}
	}

	private static string CreateEntryJson()
	{
		JsonObject entry = new()
		{
			["Id"] = "free-contract-url",
			["Kind"] = 1,
			["Title"] = "Original premium URL",
			["Target"] = "https://example.invalid",
			["BrowserId"] = "chrome",
			["BrowserProfileDirectory"] = "Profile 2",
			["X"] = 20,
			["Y"] = 30,
			["Width"] = 180,
			["Height"] = 90,
			["FontSize"] = 36,
			["Orientation"] = 90,
			["Background"] = Color.FromArgb(255, 39, 80, 120).ToArgb(),
			["Foreground"] = Color.FromArgb(255, 235, 240, 245).ToArgb(),
			["FuturePremiumObject"] = new JsonObject { ["keep"] = true },
			["__AccessShotStyle"] = new JsonObject
			{
				["Version"] = 1,
				["ThemeColors"] = false,
				["HoverBackground"] = Color.SteelBlue.ToArgb()
			}
		};
		return new JsonArray(entry).ToJsonString();
	}

	private static void CheckPolicy(Assembly assembly)
	{
		Type featureType = assembly.GetType("AccessShot.AccessShotFeature", throwOnError: true)!;
		Type policyType = assembly.GetType("AccessShot.FeaturePolicy", throwOnError: true)!;
		MethodInfo allows = policyType.GetMethod("Allows", BindingFlags.Static | BindingFlags.Public)!;
		string[] basic = { "CreateEntries", "OpenEntries", "EditEntries", "MoveEntries", "ResizeEntries", "DeleteEntries", "BackupAndRestore", "Language", "LightDarkThemes", "Undo" };
		string[] premium = { "ToolbarPosition", "ToolbarFolding", "ExtendedDesktop", "AdvancedDisplayPreferences", "ShootMode", "NeoMode", "NeoPalette", "CloneEntries", "Layers", "Rotation", "AppearanceCustomization", "FontSizeCustomization", "BrowserProfileManagement" };
		foreach (string name in basic)
			Check((bool)allows.Invoke(null, new[] { Enum.Parse(featureType, name) })!, $"FREE permits {name}");
		foreach (string name in premium)
			Check(!(bool)allows.Invoke(null, new[] { Enum.Parse(featureType, name) })!, $"FREE denies {name}");
	}

	private static string ReadStore(Assembly assembly, string path)
	{
		Type store = assembly.GetType("AccessShot.ProtectedJsonStore", throwOnError: true)!;
		return (string)store.GetMethod("ReadText", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.Invoke(null, new object[] { path })!;
	}

	private static void CheckFreeOptionButtons(Type formType, Form form)
	{
		Control toolbar = (Control)GetField(formType, form, "toolbar")!;
		Control optionsGroup = toolbar.Controls.Cast<Control>().Single(control =>
			control.GetType().GetProperty("SpanishCaption")?.GetValue(control) as string == "OPCIONES");
		Control buttons = (Control)optionsGroup.GetType().GetProperty("Buttons")!.GetValue(optionsGroup)!;
		string[] labels = buttons.Controls.Cast<Control>()
			.Select(control => control.GetType().GetProperty("SpanishTitle")?.GetValue(control) as string ?? control.Text)
			.ToArray();
		Check(new[] { "RECARGAR", "TEMA", "MODO SHOOT", "MODO NEO" }.All(labels.Contains),
			"FREE retains the common options toolbar");
	}

	private static object? GetField(Type type, object instance, string name, Type? declaringType = null)
		=> (declaringType ?? type).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.GetValue(instance);

	private static bool GetBoolField(Type type, object instance, string name) => (bool)GetField(type, instance, name)!;

	private static int GetIntField(Type type, object instance, string name) => (int)GetField(type, instance, name)!;

	private static bool ProbeModal(Form owner, Action trigger, Func<Form, bool> inspect, Func<Form, bool> matches)
	{
		bool result = false;
		using System.Windows.Forms.Timer probe = new() { Interval = 50 };
		probe.Tick += (_, _) =>
		{
			Form? dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(candidate =>
				candidate != owner && candidate.Visible && matches(candidate));
			if (dialog == null) return;
			result = inspect(dialog);
			dialog.Close();
			probe.Stop();
		};
		probe.Start();
		try { trigger(); }
		finally { probe.Stop(); }
		return result;
	}

	private static object? Invoke(Type type, object instance, string name, params object?[] args)
		=> type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.Invoke(instance, args);

	private static void Check(bool passed, string description)
	{
		checks++;
		if (!passed) throw new InvalidOperationException("FAIL: " + description);
	}
}
