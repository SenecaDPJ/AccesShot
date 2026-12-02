using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Forms;

namespace AccessShot;

internal sealed partial class MainForm : Form
{
	private const string AppDisplayName = "AccesShot 8.3.1.0";
	[CompilerGenerated]
	private sealed class _003C_003Ec__DisplayClass30_0
	{
		public Form dialog;

		public TextBox target;

		public TextBox title;

		public ComboBox? orientation;

		public ComboBox? browserProfile;

		public EntryKind kind;

		public Entry existing;

		public MainForm _003C_003E4__this;

		internal void _003CEditEntry_003Eb__1(object? sender, EventArgs args)
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Filter = _003C_003E4__this.T("Aplicaciones y accesos|*.exe;*.lnk;*.bat;*.cmd|Todos los archivos|*.*")
			};
			try
			{
				if (openFileDialog.ShowDialog(dialog) == DialogResult.OK)
				{
					target.Text = openFileDialog.FileName;
					if (string.IsNullOrWhiteSpace(title.Text))
					{
						title.Text = Path.GetFileNameWithoutExtension(openFileDialog.FileName);
					}
				}
			}
			finally
			{
				((IDisposable)(object)openFileDialog)?.Dispose();
			}
		}

		internal void _003CEditEntry_003Eb__0(object? sender, EventArgs args)
		{
			if (string.IsNullOrWhiteSpace(title.Text))
			{
				MessageBox.Show(_003C_003E4__this.T("Indica un nombre."));
				return;
			}
			if (kind == EntryKind.Application && (target == null || !AppTargets.Exists(target.Text)))
			{
				MessageBox.Show(_003C_003E4__this.T("Selecciona un archivo existente o una app instalada de Windows."));
				return;
			}
			if (kind == EntryKind.Url && (target == null || !Uri.TryCreate(target.Text.Trim(), UriKind.Absolute, out Uri result) || (result.Scheme != Uri.UriSchemeHttps && result.Scheme != Uri.UriSchemeHttp) || string.IsNullOrWhiteSpace(result.Host)))
			{
				MessageBox.Show(_003C_003E4__this.T("Introduce una dirección HTTP o HTTPS válida."));
				return;
			}
			Entry entry = existing ?? new Entry
			{
				Kind = kind,
				X = 24 + _003C_003E4__this.entries.Count % 6 * 170,
				Y = 24 + _003C_003E4__this.entries.Count / 6 * 90
			};
			entry.Title = title.Text.Trim();
			entry.Target = target?.Text.Trim() ?? "";
			if (existing == null)
			{
				_003C_003E4__this.entries.Add(entry);
			}
			_003C_003E4__this.selected = entry;
			_003C_003E4__this.Save();
			_003C_003E4__this.Render();
			dialog.DialogResult = DialogResult.OK;
			dialog.Close();
		}
	}

	internal readonly List<Entry> entries = new List<Entry>();

	private sealed class UndoRecord
	{
		public string Payload { get; set; } = "";
		public string ResultHash { get; set; } = "";
	}

	private sealed class DisplayModePreferences
	{
		public int ShootModeState { get; set; }
		public int NeoInk { get; set; }
		public bool NeoMode { get; set; }
		public bool AllScreensMode { get; set; }
		public int ToolbarPosition { get; set; } = 1;
		public bool ToolbarFolded { get; set; }
		public bool ToolbarCreateOpen { get; set; }
		public bool ToolbarModesOpen { get; set; }
		public bool ToolbarOptionsOpen { get; set; }
		[JsonExtensionData]
		public Dictionary<string, JsonElement>? AdditionalData { get; set; }
	}

	private DisplayModePreferences? storedDisplayModePreferences;

	private static readonly Color DesktopKey = VisualDesign.DesktopKey;
	private static readonly Color MoveSelectionTint = Color.FromArgb(37, 146, 35);
	private static readonly Color DeleteSelectionTint = Color.FromArgb(205, 40, 56);

	private Color? ActiveSelectionTint => deleteMode ? DeleteSelectionTint : moveMode ? MoveSelectionTint : null;

	private readonly Panel canvas = new Panel
	{
		Dock = DockStyle.Fill,
		AutoScroll = true
	};

	private readonly string dataFile = Path.Combine(Environment.GetEnvironmentVariable("ACCESS_SHOT_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AccessShot"), "entries.json");

	private readonly Panel headerPanel = new Panel
	{
		Dock = DockStyle.Top,
		Size = new Size(1120, ActionGroup.CaptionHeight + ActionGroup.ButtonRowHeight + 16),
		BackColor = VisualDesign.ToolbarFill(true)
	};

	private readonly Label canvasHeaderCaption = new Label
	{
		Text = "LIENZO",
		AutoSize = false,
		Height = 24,
		Padding = new Padding(7, 0, 7, 0),
		TextAlign = ContentAlignment.MiddleLeft,
		BackColor = Color.FromArgb(36, 42, 50),
		ForeColor = VisualDesign.ThemeText(true),
		Visible = true
	};

	private Font? canvasHeaderNeoFont;

	private readonly ToolbarPanel toolbar = new ToolbarPanel
	{
		Location = Point.Empty,
		Size = new Size(860, ActionGroup.CaptionHeight + ActionGroup.ButtonRowHeight + 16),
		AutoSize = false,
		WrapContents = true,
		FlowDirection = FlowDirection.LeftToRight,
		Padding = new Padding(8),
		BackColor = VisualDesign.ToolbarFill(true)
	};

	private readonly Panel headerUtilities = new Panel
	{
		BackColor = VisualDesign.ToolbarFill(true)
	};

	private const int HeaderUtilityWidth = 260;
	private const int HeaderUtilityGap = 8;

	private readonly Panel offscreenNotice = new Panel
	{
		Size = new Size(420, 62),
		BackColor = Color.FromArgb(20, 25, 34),
		BorderStyle = BorderStyle.FixedSingle,
		Anchor = (AnchorStyles.Top | AnchorStyles.Right),
		Visible = false
	};

	private readonly Label offscreenText = new Label
	{
		Location = new Point(10, 4),
		Size = new Size(365, 50),
		ForeColor = Color.White,
		BackColor = Color.Transparent,
		Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
		TextAlign = ContentAlignment.MiddleLeft
	};

	private readonly Button closeNotice = new Button
	{
		Text = "×",
		Location = new Point(378, 12),
		Size = new Size(32, 32),
		FlatStyle = FlatStyle.Flat,
		ForeColor = Color.White,
		BackColor = Color.FromArgb(45, 55, 70),
		Font = new Font("Segoe UI", 15f, FontStyle.Bold),
		TabStop = false
	};

	private const string GitHubHomeUrl = "https://github.com/SenecaDPJ";
	private const string CanvasHeadingEntryId = "aef45de68efc4357a53895ccf314655f";

	private static readonly Dictionary<string, (string Spanish, string English)> StarterTitles = new()
	{
		[CanvasHeadingEntryId] = ("MIS ACCESOS", "MY SHORTCUTS"),
		["defa01b27b2448f39953031305b678c7"] = ("AccesShot en GitHub", "AccesShot on GitHub"),
		["f53634c442eb43848b48c98a239c1c9a"] = ("ETIQUETA DE EJEMPLO", "SAMPLE LABEL"),
		["76740506ff2a46a79855b976ad6d27b5"] = ("URL DE EJEMPLO", "SAMPLE URL")
	};

	private readonly Panel signaturePanel = new Panel
	{
		Size = new Size(340, 30),
		BackColor = Color.FromArgb(20, 23, 30)
	};

	private readonly Label signatureText = new Label
	{
		Text = "© David De Prado · 2026",
		Location = new Point(5, 2),
		Size = new Size(160, 20),
		TextAlign = ContentAlignment.MiddleCenter,
		Font = new Font("Segoe UI", 8f, FontStyle.Regular),
		BackColor = Color.Transparent
	};

	private readonly GitHubPillButton githubHomeButton = new GitHubPillButton
	{
		Text = "github.com/SenecaDPJ",
		Location = new Point(165, 2),
		Size = new Size(170, 20),
		Font = new Font("Segoe UI", 8f, FontStyle.Bold),
		AccessibleName = "Abrir HOME de GitHub de SenecaDPJ"
	};

	private Entry? selected;

	private readonly HashSet<Entry> selectedEntries = new HashSet<Entry>();

	private readonly Dictionary<Entry, Point> dragStarts = new Dictionary<Entry, Point>();

	private bool selectionBoxActive;
	private int selectionPreviewCount;

	private bool selectionAdditive;

	private bool ctrlDragPending;

	private bool ctrlDragActive;

	private Entry? selectionInitiator;

	private readonly HashSet<Entry> selectionBase = new HashSet<Entry>();

	private Point selectionBoxStart;

	private Point selectionBoxCurrent;

	private readonly string undoFile = Path.Combine(Environment.GetEnvironmentVariable("ACCESS_SHOT_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AccessShot"), "undo.json");

	private readonly string preferencesFile = Path.Combine(Environment.GetEnvironmentVariable("ACCESS_SHOT_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AccessShot"), "preferences.json");

	private readonly string displayModesFile = Path.Combine(Environment.GetEnvironmentVariable("ACCESS_SHOT_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AccessShot"), "display-modes.json");

	private readonly string languageFile = Path.Combine(Environment.GetEnvironmentVariable("ACCESS_SHOT_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AccessShot"), "language.json");

	private readonly string themeFile = Path.Combine(Environment.GetEnvironmentVariable("ACCESS_SHOT_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AccessShot"), "theme.json");

	private string? lastSavedConfiguration;

	private string? lastDiskSnapshot;
	private bool storageLoadBlocked;
	private bool legacySidecarProtectionFailed;
	private string? legacySidecarFailurePath;

	private string backupDirectory = "";

	private readonly ReliefHintLabel optionsHint = new ReliefHintLabel
	{
		Text = "Opciones = Ctrl + O",
		Left = 0,
		Top = 0,
		Width = 190,
		Height = 22,
		Cursor = Cursors.Hand,
		BackColor = Color.Transparent,
		TabStop = true
	};

	private readonly ToolTip backupTip = new ToolTip();

	private readonly BackupButton backupButton = new BackupButton
	{
		Width = 56,
		Height = 40,
		Top = 0,
		FlatStyle = FlatStyle.Flat,
		AccessibleName = "Crear copia de seguridad del JSON"
	};

	private bool dark = true;

	private string language = "es";

	private bool moveMode;

	private bool deleteMode;

	private ActionTile? moveButton;

	private ActionTile? deleteModeButton;

	private readonly ActionTile deleteButton;

	private ActionTile? themeButton;

	private ActionTile? shootModeButton;

	private ActionTile? neoModeButton;

	private readonly Button neoPalette = new() { Width = 25, Height = ActionTile.NeoBodyHeight,
		Margin = new Padding(3, ActionTile.LayoutVerticalMargin + ActionTile.NeoBodyTopInset, 3, 0),
		FlatStyle = FlatStyle.Flat, BackColor = Color.Black, Padding = Padding.Empty, Cursor = Cursors.Hand,
		UseVisualStyleBackColor = false };
	private readonly LanguageTile languageTile = new LanguageTile();

	private readonly LayoutCapsule screenModeButton = new(screens: true);

	private readonly ModeWarningBanner modeWarning = new ModeWarningBanner();
	private readonly SelectionHelpBanner selectionHelp = new SelectionHelpBanner();

	private bool allScreensMode;
	private bool neoMode;
	private bool closeNoticeHovered;
	private bool layingOutToolbar;

	private const int ShootModeOff = 0;
	private const int ShootModeCanvas = 1;
	private const int ShootModeFull = 2;
	private int shootModeState = ShootModeOff;
	private bool FullShootMode => shootModeState == ShootModeFull;

	private int dismissedOffscreenCount = -1;

	private bool IsEnglish => language == "en";

	private string T(string spanish) => UiText.Translate(spanish, IsEnglish);

	private string F(string spanishFormat, params object[] values) => string.Format(T(spanishFormat), values);

	internal string TranslateUi(string spanish) => T(spanish);

	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if (ActiveControl is TextBoxBase || ActiveControl is ComboBox) return base.ProcessCmdKey(ref msg, keyData);
		if (keyData == (Keys.Control | Keys.O)) { OpenOptions(); return true; }
		if (keyData == (Keys.Control | Keys.Z) && FeaturePolicy.Allows(AccessShotFeature.Undo) && UndoAvailable()) { UndoLastAction(); return true; }
		if (keyData == Keys.Delete && deleteMode && FeaturePolicy.Allows(AccessShotFeature.DeleteEntries)) { DeleteSelected(); return true; }
		if (keyData == Keys.Escape && (selectionBoxActive || ctrlDragPending))
		{
			selectionBoxActive = false; ctrlDragPending = false; ctrlDragActive = false; selectionAdditive = false; selectionInitiator = null; selectionBase.Clear(); canvas.Capture = false;
			foreach (EntryTile tile in canvas.Controls.OfType<EntryTile>()) { tile.Dragging = false; tile.SelectionOnlyClick = false; tile.Capture = false; }
			RenderSelection();
			canvas.Invalidate(); return true;
		}
		if (keyData == Keys.Escape && dragStarts.Count > 0)
		{
			foreach (EntryTile tile in canvas.Controls.OfType<EntryTile>()) if (dragStarts.TryGetValue(tile.Item, out Point start)) { tile.Location = start; tile.Dragging = false; tile.Capture = false; }
			dragStarts.Clear(); canvas.Invalidate(); return true;
		}
		if (keyData == Keys.Escape && selectedEntries.Count > 0) { selectedEntries.Clear(); selected = null; RenderSelection(); return true; }
		return base.ProcessCmdKey(ref msg, keyData);
	}

	public MainForm()
	{
		ProtectLegacySidecars();
		language = LoadLanguagePreference();
		if (legacySidecarProtectionFailed)
			MessageBox.Show(null, string.Format(T("No se pudo proteger este archivo auxiliar de AccesShot: {0}. No guardes cambios hasta revisarlo."), legacySidecarFailurePath), AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
		dark = LoadThemePreference();
		LoadDisplayModePreferences();
		Text = EditionWindowTitle(T(AppDisplayName));
		base.Width = 1120;
		base.Height = 760;
		MinimumSize = new Size(640, 480);
		base.StartPosition = FormStartPosition.Manual;
		base.Bounds = allScreensMode ? GetAllScreensWorkingArea() : GetPrimaryWorkingArea();
		base.WindowState = allScreensMode ? FormWindowState.Normal : FormWindowState.Maximized;
		BackColor = VisualDesign.CanvasFill(dark);
		TransparencyKey = Color.Empty;
		base.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
		ActionGroup actionGroup = new ActionGroup("CREAR", 3);
		ActionGroup actionGroup2 = new ActionGroup("MODOS", 3);
		ActionGroup actionGroup3 = new ActionGroup("OPCIONES", 4);
		const int categoryGap = 80;
		actionGroup.Margin = new Padding(0, 0, categoryGap, 0);
		// Split the former MODOS-to-OPCIONES gap evenly around IDIOMA.
		actionGroup2.Margin = Padding.Empty;
		actionGroup3.Margin = Padding.Empty;
		const int formerLanguageSideGap = 16;
		const int languageSideGap = (categoryGap + formerLanguageSideGap * 2) / 2;
		languageTile.Size = new Size(languageTile.Width, ActionTile.NeoBodyHeight);
		int languageTopMargin = ActionGroup.CaptionHeight + ActionTile.LayoutVerticalMargin + ActionTile.NeoBodyTopInset;
		int languageBottomMargin = ActionGroup.CaptionHeight + ActionGroup.ButtonRowHeight
			- languageTopMargin - languageTile.Height;
		languageTile.Margin = new Padding(languageSideGap, languageTopMargin, languageSideGap, languageBottomMargin);
		AddAction(actionGroup, "APLICACIÓN", "application", Color.FromArgb(255, 161, 91), delegate
		{
			EditEntry(EntryKind.Application);
		}, linger: true);
		AddAction(actionGroup, "URL", "url", Color.FromArgb(0, 220, 245), delegate
		{
			EditEntry(EntryKind.Url);
		}, linger: true);
		AddAction(actionGroup, "ETIQUETA", "label", Color.FromArgb(223, 134, 224), delegate
		{
			EditEntry(EntryKind.Label);
		}, linger: true);
		moveButton = AddAction(actionGroup2, "MODO MOVER", "move", Color.LimeGreen, ToggleMove, trackOperation: false);
		deleteModeButton = AddAction(actionGroup2, "MODO ELIMINAR", "deleteModeFocus", Color.Gold, ToggleDelete, trackOperation: false, activeAccent: Color.FromArgb(175, 45, 55));
		deleteButton = AddAction(actionGroup2, "ELIMINAR", "delete", Color.LightCoral, DeleteSelected, trackOperation: false);
		AddAction(actionGroup3, "RECARGAR", "reload", Color.MediumAquamarine, Reload, linger: true);
		themeButton = AddAction(actionGroup3, "TEMA", "theme", Color.Khaki, ToggleTheme, trackOperation: false);
		shootModeButton = AddAction(actionGroup3, "MODO SHOOT", null, Color.DeepSkyBlue, ToggleShootMode, trackOperation: false);
		neoModeButton = AddAction(actionGroup3, "MODO NEO", null, NeoTheme.Ink, ToggleNeoMode, trackOperation: false);
		neoModeButton.Active = neoMode;
		UpdateThemeButton();
		toolbar.Controls.Add(actionGroup);
		toolbar.Controls.Add(actionGroup2);
		neoPalette.Click += (_, _) => ChooseNeoInk();
		neoPalette.MouseEnter += (_, _) => neoPalette.ForeColor = FeaturePolicy.Allows(AccessShotFeature.NeoPalette)
			? NeoTheme.HoverInk : Color.FromArgb(104, 143, 122);
		neoPalette.MouseLeave += (_, _) => neoPalette.ForeColor = FeaturePolicy.Allows(AccessShotFeature.NeoPalette)
			? NeoTheme.Ink : Color.FromArgb(104, 143, 122);
		neoPalette.FlatAppearance.MouseOverBackColor = Color.Black;
		neoPalette.Font = new Font(NeoTheme.FontName, 7.5f, FontStyle.Bold);
		if (neoMode) actionGroup3.Buttons.Controls.Add(neoPalette);
		languageTile.Activated += delegate { ToggleLanguage(); };
		toolbar.Controls.Add(languageTile);
		toolbar.Controls.Add(actionGroup3);
		screenModeButton.Selected += next => { if ((next == 1) != allScreensMode) ToggleScreenMode(); };
		headerPanel.Controls.Add(toolbar);
		headerPanel.Controls.Add(headerUtilities);
		InitializeLayoutSelector();
		UpdateUpgradeHints();
		headerPanel.Paint += (_, e) =>
		{
			if (layoutMode == 1 || panelFolded) return;
			if (neoMode) NeoTheme.DrawFrame(e.Graphics, headerPanel.ClientRectangle);
			else VisualDesign.DrawFrame(e.Graphics, headerPanel.ClientRectangle, dark);
		};
		base.Resize += delegate
		{
			LayoutToolbarHeader();
			LayoutSignaturePanel();
			PositionModeWarning();
			PositionOffscreenNotice();
		};
		base.Controls.Add(canvas);
		base.Controls.Add(canvasHeaderCaption);
		offscreenNotice.Controls.Add(offscreenText);
		offscreenNotice.Controls.Add(closeNotice);
		offscreenNotice.Paint += (_, e) =>
		{
			if (neoMode) NeoTheme.DrawFrame(e.Graphics, offscreenNotice.ClientRectangle);
		};
		base.Controls.Add(offscreenNotice);
		offscreenNotice.BringToFront();
		signaturePanel.Controls.Add(signatureText);
		signaturePanel.Controls.Add(githubHomeButton);
		base.Controls.Add(signaturePanel);
		headerUtilities.Controls.Add(optionsHint);
		headerUtilities.Controls.Add(screenModeButton);
		headerUtilities.Controls.Add(backupButton);
		backupButton.FlatAppearance.BorderColor = Color.FromArgb(0, 220, 245);
		backupButton.FlatAppearance.BorderSize = 1;
		neoPalette.ForeColor = neoPalette.FlatAppearance.BorderColor = NeoTheme.Ink;
		backupButton.BackColor = headerUtilities.BackColor;
		backupButton.ForeColor = Color.FromArgb(0, 220, 245);
		backupButton.Click += delegate { CreateBackup(); };
		Disposed += (_, _) =>
		{
			backupTip.Dispose();
			canvasHeaderNeoFont?.Dispose();
		};
		optionsHint.Click += delegate { OpenOptions(); };
		optionsHint.KeyDown += delegate(object? _, KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OpenOptions(); };
		signaturePanel.Dock = DockStyle.None;
		signaturePanel.Height = 30;
		signatureText.Size = new Size(160, 26);
		signatureText.Anchor = AnchorStyles.Top | AnchorStyles.Left;
		githubHomeButton.Anchor = AnchorStyles.Top | AnchorStyles.Left;
		LayoutSignaturePanel();
		githubHomeButton.Activated += delegate
		{
			OpenGitHubHome();
		};
		base.Controls.Add(modeWarning);
		base.Controls.Add(selectionHelp);
		base.Controls.Add(headerPanel);
		UpdateSignatureTheme();
		closeNotice.FlatAppearance.BorderSize = 0;
		closeNotice.MouseEnter += (_, _) =>
		{
			closeNoticeHovered = true;
			if (neoMode) closeNotice.ForeColor = NeoTheme.Surface;
		};
		closeNotice.MouseLeave += (_, _) =>
		{
			closeNoticeHovered = false;
			if (neoMode) closeNotice.ForeColor = NeoTheme.Ink;
		};
		closeNotice.Click += delegate
		{
			dismissedOffscreenCount = CountOffscreenObjects();
			offscreenNotice.Visible = false;
		};
		canvas.ClientSizeChanged += delegate
		{
			UpdateOffscreenNotice();
			canvas.Invalidate();
		};
		canvas.MouseDown += CanvasMouseDown;
		canvas.MouseMove += CanvasMouseMove;
		canvas.MouseUp += CanvasMouseUp;
		canvas.Paint += CanvasPaint;
#if !ACCESS_SHOT_GITHUB
		TrackShootGeometry(this);
#endif
		LoadPreferences();
		UpdateLanguageUi();
		base.Shown += delegate
		{
			if (allScreensMode) FitExtendedWindow();
			LayoutToolbarHeader();
			Render();
			LayoutSignaturePanel();
			PositionModeWarning();
			PositionOffscreenNotice();
			UpdateOffscreenNotice();
		};
		LoadEntries();
		Render();
		UpdateScreenModeButton();
		LayoutToolbarHeader();
		LayoutSignaturePanel();
		base.FormClosing += delegate
		{
			Save();
			SaveDisplayModePreferences();
		};
	}

	private ActionTile AddAction(ActionGroup group, string title, string? illustration, Color accent, Action action,
		bool trackOperation = true, Color? activeAccent = null, bool linger = false)
	{
		ActionTile actionTile = new ActionTile(title, illustration, accent, activeAccent ?? accent);
		actionTile.Click += delegate
		{
			if (trackOperation) actionTile.RunOperation(action, linger);
			else action();
		};
		group.Buttons.Controls.Add(actionTile);
		return actionTile;
	}

	private void ShowUpgradePrompt(AccessShotFeature feature, IWin32Window? owner = null)
	{
		string prompt = FeaturePolicy.UpgradeMessageSpanishFor(feature);
		if (prompt.Length == 0) return;
#if ACCESS_SHOT_GITHUB
		if (FeaturePolicy.IsGitHubFreemiumFeature(feature))
		{
			ShowGitHubFreemiumPrompt(owner);
			return;
		}
		ShowGitHubStorePrompt(owner);
		return;
#elif STORE_MSIX && ACCESS_SHOT_FREE
		if (feature is AccessShotFeature.NeoMode or AccessShotFeature.ExtendedDesktop or AccessShotFeature.BasicColorCustomization)
		{
			string instructions = IsEnglish
				? "Send ACCESSHOT to @senek777 in a private TikTok message. We’ll reply with a Microsoft Store code. Open TikTok?"
				: "Envía ACCESSHOT a @senek777 por mensaje privado en TikTok. Te responderemos con un código para Microsoft Store. ¿Abrir TikTok?";
			if (MessageBox.Show(owner ?? this, T(prompt) + "\n\n" + instructions,
				T(AppDisplayName), MessageBoxButtons.YesNo, MessageBoxIcon.Information,
				MessageBoxDefaultButton.Button2) == DialogResult.Yes)
			{
				try
				{
					Process.Start(new ProcessStartInfo("https://www.tiktok.com/@senek777") { UseShellExecute = true });
				}
				catch (System.ComponentModel.Win32Exception)
				{
					MessageBox.Show(owner ?? this, IsEnglish ? "Open TikTok in your browser and find @senek777."
						: "Abre TikTok en el navegador y busca @senek777.", T(AppDisplayName));
				}
			}
			return;
		}
#endif
		MessageBox.Show(owner ?? this, T(prompt), T(AppDisplayName), MessageBoxButtons.OK, MessageBoxIcon.Information);
	}

#if ACCESS_SHOT_GITHUB
	private void ShowGitHubFreemiumPrompt(IWin32Window? owner)
	{
		using Form dialog = new()
		{
			Text = T("Activar FREEMIUM"),
			ClientSize = new Size(540, 300),
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterParent,
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = false
		};
		Label instructions = new()
		{
			Text = T("Envía ACCESSHOT por mensaje privado a @senek777 en TikTok. Incluye este identificador y pega aquí el código que recibirás."),
			Location = new Point(16, 16),
			Size = new Size(508, 52)
		};
		Label idLabel = new() { Text = T("Identificador de esta instalación:"), Location = new Point(16, 82), AutoSize = true };
		TextBox idBox = new() { Text = GitHubFreemiumLicense.InstallationId, Location = new Point(16, 104), Width = 508, ReadOnly = true };
		Label codeLabel = new() { Text = T("Código FREEMIUM:"), Location = new Point(16, 142), AutoSize = true };
		TextBox codeBox = new() { Location = new Point(16, 164), Width = 508 };
		Button openTikTok = new() { Text = T("Abrir TikTok"), Location = new Point(16, 228), Size = new Size(116, 32) };
		Button copyRequest = new() { Text = T("Copiar solicitud"), Location = new Point(140, 228), Size = new Size(130, 32) };
		Button activate = new() { Text = T("Activar"), Location = new Point(360, 228), Size = new Size(80, 32), DialogResult = DialogResult.None };
		Button cancel = new() { Text = T("Cancelar"), Location = new Point(444, 228), Size = new Size(80, 32), DialogResult = DialogResult.Cancel };
		openTikTok.Click += (_, _) => OpenExternalUrl("https://www.tiktok.com/@senek777", "https://www.tiktok.com/@senek777");
		copyRequest.Click += (_, _) =>
		{
			try { Clipboard.SetText("ACCESSHOT " + idBox.Text); }
			catch { MessageBox.Show(dialog, T("No se pudo copiar la solicitud."), T(AppDisplayName), MessageBoxButtons.OK, MessageBoxIcon.Information); }
		};
		activate.Click += (_, _) =>
		{
			if (!GitHubFreemiumLicense.TryActivate(codeBox.Text, out string reason))
			{
				string message = reason == "installation"
					? T("El código pertenece a otra instalación.")
					: T("El código no es válido para AccesShot GitHub.");
				MessageBox.Show(dialog, message, T("Activar FREEMIUM"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
				return;
			}
			dialog.DialogResult = DialogResult.OK;
			dialog.Close();
		};
		dialog.AcceptButton = activate;
		dialog.CancelButton = cancel;
		dialog.Controls.AddRange(new Control[] { instructions, idLabel, idBox, codeLabel, codeBox, openTikTok, copyRequest, activate, cancel });
		if (dialog.ShowDialog(owner ?? this) != DialogResult.OK) return;
		LoadDisplayModePreferences();
		if (neoMode && neoPalette.Parent == null && neoModeButton?.Parent != null) neoModeButton.Parent.Controls.Add(neoPalette);
		if (allScreensMode && IsHandleCreated)
		{
			WindowState = FormWindowState.Normal;
			FitExtendedWindow();
		}
		UpdateUpgradeHints();
		UpdateScreenModeButton();
		if (neoModeButton != null) neoModeButton.Active = neoMode;
		ApplyThemeSurfaces();
		LayoutToolbarHeader();
		UpdateModeHint();
		Render();
	}

	private void ShowGitHubStorePrompt(IWin32Window? owner)
	{
		string message = T("Las funciones PRO solo están disponibles en Microsoft Store. La ficha FREE estará disponible allí cuando se publique. ¿Abrir Microsoft Store?");
		if (MessageBox.Show(owner ?? this, message, T(AppDisplayName), MessageBoxButtons.YesNo, MessageBoxIcon.Information,
			MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
		OpenExternalUrl("ms-windows-store://pdp/?ProductId=9NHFVHN6VWQB", "https://apps.microsoft.com/detail/9NHFVHN6VWQB");
	}

	private static void OpenExternalUrl(string primaryUrl, string fallbackUrl)
	{
		try
		{
			Process.Start(new ProcessStartInfo(primaryUrl) { UseShellExecute = true });
		}
		catch
		{
			try { Process.Start(new ProcessStartInfo(fallbackUrl) { UseShellExecute = true }); }
			catch { }
		}
	}
#endif

	private bool RequireFeature(AccessShotFeature feature, IWin32Window? owner = null)
	{
		if (FeaturePolicy.Allows(feature)) return true;
		ShowUpgradePrompt(feature, owner);
		return false;
	}

	private void RunFeatureAction(AccessShotFeature feature, Action action, IWin32Window? owner = null)
	{
		if (RequireFeature(feature, owner)) action();
	}

	private void AddFeatureAction(ContextActionWindow menu, string caption, AccessShotFeature feature, Action action,
		bool enabled = true, bool destructive = false)
	{
		bool allowed = FeaturePolicy.Allows(feature);
		string upgradeHint = allowed ? string.Empty : T(FeaturePolicy.UpgradeMessageSpanishFor(feature));
		menu.AddAction(caption, () => RunFeatureAction(feature, action, menu),
			enabled: allowed ? enabled : true,
			destructive: destructive,
			upgradeLocked: !allowed,
			upgradeHint: upgradeHint);
	}

	private void MarkUpgradeControl(Control control, AccessShotFeature feature)
	{
		bool locked = !FeaturePolicy.Allows(feature);
		string hint = locked ? T(FeaturePolicy.UpgradeMessageSpanishFor(feature)) : string.Empty;
		control.AccessibleDescription = hint;
		backupTip.SetToolTip(control, hint);
		if (control is ActionTile tile) tile.UpgradeLocked = locked;
		else if (control is LayoutCapsule capsule) capsule.UpgradeLocked = locked;
		else if (control is FoldButton fold) fold.UpgradeLocked = locked;
		else if (control is Button button && locked) DimUpgradeButton(button);
	}

	private void DimUpgradeButton(Button button)
	{
		button.UseVisualStyleBackColor = false;
		button.FlatStyle = FlatStyle.Flat;
		button.BackColor = button == neoPalette || neoMode ? Color.FromArgb(31, 35, 37)
			: dark ? Color.FromArgb(48, 51, 56) : Color.FromArgb(216, 220, 224);
		button.ForeColor = button == neoPalette || neoMode ? Color.FromArgb(104, 143, 122)
			: dark ? Color.FromArgb(151, 158, 166) : Color.FromArgb(108, 114, 120);
		button.FlatAppearance.BorderColor = button.ForeColor;
		button.FlatAppearance.MouseOverBackColor = button.BackColor;
	}

	private void UpdateUpgradeHints()
	{
		MarkUpgradeControl(shootModeButton!, AccessShotFeature.ShootMode);
		MarkUpgradeControl(neoModeButton!, AccessShotFeature.NeoMode);
		MarkUpgradeControl(neoPalette, AccessShotFeature.NeoPalette);
		MarkUpgradeControl(screenModeButton, AccessShotFeature.ExtendedDesktop);
		MarkUpgradeControl(layoutSelector, AccessShotFeature.ToolbarPosition);
		MarkUpgradeControl(panelFold, AccessShotFeature.ToolbarFolding);
		MarkUpgradeControl(createFold, AccessShotFeature.ToolbarFolding);
		MarkUpgradeControl(modesFold, AccessShotFeature.ToolbarFolding);
		MarkUpgradeControl(optionsFold, AccessShotFeature.ToolbarFolding);
	}

	private static Rectangle GetPrimaryWorkingArea()
	{
		return Screen.PrimaryScreen?.WorkingArea
			?? Screen.AllScreens.FirstOrDefault()?.WorkingArea
			?? new Rectangle(0, 0, 1120, 760);
	}

	private static Rectangle GetAllScreensWorkingArea()
	{
		Screen[] screens = Screen.AllScreens;
		if (screens.Length == 0) return GetPrimaryWorkingArea();
		return screens.Select(screen => screen.WorkingArea).Aggregate((current, next) => Rectangle.Union(current, next));
	}

	private Point GetCanvasScreenOffset()
	{
		if (!canvas.IsHandleCreated || !headerPanel.IsHandleCreated)
			return new Point(headerPanel.Left + CanvasStart.X - canvas.Left, headerPanel.Top + CanvasStart.Y - canvas.Top);
		Point contentOrigin = headerPanel.PointToScreen(CanvasStart);
		Point canvasOrigin = canvas.PointToScreen(Point.Empty);
		return new Point(contentOrigin.X - canvasOrigin.X, contentOrigin.Y - canvasOrigin.Y);
	}

	private Rectangle GetPrimaryClientAnchor()
	{
		if (!allScreensMode) return new Rectangle(Point.Empty, ClientSize);
		if (!IsHandleCreated) return ClientRectangle;
		Rectangle primaryArea = Screen.PrimaryScreen?.WorkingArea ?? GetAllScreensWorkingArea();
		Rectangle clientScreenArea = RectangleToScreen(ClientRectangle);
		Rectangle visiblePrimaryArea = Rectangle.Intersect(primaryArea, clientScreenArea);
		if (visiblePrimaryArea.Width <= 0 || visiblePrimaryArea.Height <= 0) return Rectangle.Empty;
		return new Rectangle(visiblePrimaryArea.Left - clientScreenArea.Left,
			visiblePrimaryArea.Top - clientScreenArea.Top, visiblePrimaryArea.Width, visiblePrimaryArea.Height);
	}

	private Rectangle GetToolbarAnchor()
	{
		if (layoutMode != 2 || !allScreensMode || !IsHandleCreated) return GetPrimaryClientAnchor();
		Rectangle client = RectangleToScreen(ClientRectangle);
		Rectangle visible = Screen.AllScreens.Select(screen => Rectangle.Intersect(client, screen.WorkingArea))
			.Where(area => area.Width > 0 && area.Height > 0)
			.OrderByDescending(area => area.Right).ThenBy(area => area.Top).FirstOrDefault();
		if (visible.IsEmpty) return Rectangle.Empty;
		visible.Offset(-client.X, -client.Y);
		return visible;
	}
	private Rectangle GetPrimaryClientAnchorForSignature() => GetPrimaryClientAnchor();

	private Rectangle GetEntryViewportBounds(Entry item)
	{
		Point offset = GetCanvasScreenOffset();
		Size size = DisplaySize(item);
		return new Rectangle(item.X + offset.X, item.Y + offset.Y, size.Width, size.Height);
	}

	private void LayoutToolbarHeader()
	{
		if (layingOutToolbar || toolbar.IsDisposed || toolbar.Controls.Count == 0) return;
		layingOutToolbar = true;
		headerPanel.SuspendLayout();
		try
		{
			Rectangle anchor = GetToolbarAnchor();
			if (allScreensMode && anchor.Width <= 0)
			{
				headerPanel.Visible = false;
				canvasHeaderCaption.Visible = false;
				return;
			}
			headerPanel.Visible = true;
			ArrangeAlternateToolbar(anchor);
			headerPanel.BringToFront();
		}
		finally
		{
			headerPanel.ResumeLayout();
			layingOutToolbar = false;
		}
		Point origin = GetCanvasScreenOffset();
		foreach (EntryTile tile in canvas.Controls.OfType<EntryTile>())
			tile.Location = new Point(tile.Item.X + origin.X, tile.Item.Y + origin.Y);
		PerformLayout();
		LayoutCanvasHeaderCaption();
		PositionModeWarning();
		PositionOffscreenNotice();
	}

	private void LayoutCanvasHeaderCaption()
	{
		if (canvasHeaderCaption.IsDisposed) return;
		canvasHeaderCaption.Text = T("LIENZO");
		if (neoMode)
		{
			canvasHeaderNeoFont ??= new Font(NeoTheme.FontName, 9f, FontStyle.Bold, GraphicsUnit.Point);
			canvasHeaderCaption.Font = canvasHeaderNeoFont;
			canvasHeaderCaption.BackColor = NeoTheme.Surface;
			canvasHeaderCaption.ForeColor = NeoTheme.Ink;
		}
		else
		{
			canvasHeaderCaption.Font = Font;
			canvasHeaderCaption.BackColor = dark ? Color.FromArgb(36, 42, 50) : Color.FromArgb(222, 232, 239);
			canvasHeaderCaption.ForeColor = VisualDesign.ThemeText(dark);
		}
		int width = canvasHeaderCaption.GetPreferredSize(Size.Empty).Width;
		Rectangle anchor = GetPrimaryClientAnchor();
		if (allScreensMode && anchor.Width <= 0)
		{
			canvasHeaderCaption.Visible = false;
			return;
		}
		canvasHeaderCaption.Visible = true;
		canvasHeaderCaption.SetBounds(headerPanel.Left + CanvasStart.X + 8, headerPanel.Top + CanvasStart.Y + 4,
			Math.Min(width, Math.Max(1, anchor.Width - 16)), canvasHeaderCaption.Height);
		canvasHeaderCaption.BringToFront();
	}

	private void LayoutHeaderUtilities()
	{
		if (headerUtilities.IsDisposed || headerUtilities.Width <= 0 || headerUtilities.Height <= 0) return;
		UpdateSelectorStyle();
		if (panelFolded) return;
		int width = headerUtilities.Width;
		int hintWidth = Math.Min(width - 4, TextRenderer.MeasureText(optionsHint.Text, optionsHint.Font).Width + 26);
		optionsHint.SetBounds((width - hintWidth) / 2, 2, hintWidth, optionsHint.Height);
		int y = optionsHint.Bottom + 6;
		layoutSelector.Visible = screenModeButton.Visible = panelFold.Visible = foldCaption.Visible = true;
		if (layoutMode != 1)
		{
			layoutSelector.Location = layoutSelector.Parent == headerUtilities ? new Point((width - layoutSelector.Width) / 2, y) : layoutSelector.Location;
			screenModeButton.Location = new Point((width - screenModeButton.Width) / 2, y + layoutSelector.Height + 4);
			backupButton.Location = new Point((width - backupButton.Width) / 2, screenModeButton.Bottom + 5);
			PlaceFooter(saveCaption, backupButton);
			if (panelFold.Parent == headerUtilities)
				panelFold.Location = new Point((width - panelFold.Width) / 2, saveCaption.Bottom + 5);
			PlaceFooter(foldCaption, panelFold);
			return;
		}
		int left = (width / 2 - layoutSelector.Width) / 2;
		int actionCenter = width * 3 / 4;
		layoutSelector.Location = new Point(headerUtilities.Left + left, headerUtilities.Top + y);
		screenModeButton.Location = new Point(left, y + layoutSelector.Height + 4);
		backupButton.Location = new Point(actionCenter - backupButton.Width / 2, y + (layoutSelector.Height - backupButton.Height) / 2);
		panelFold.Location = new Point(headerUtilities.Left + actionCenter - panelFold.Width / 2,
			headerUtilities.Top + screenModeButton.Top + (screenModeButton.Height - panelFold.Height) / 2);
		PlaceFooter(saveCaption, backupButton);
		PlaceFooter(foldCaption, panelFold);
	}
	private void LayoutSignaturePanel()
	{
		if (signaturePanel.IsDisposed) return;
		Rectangle anchor = GetPrimaryClientAnchorForSignature();
		int availableWidth = Math.Max(1, anchor.Width - 16);
		int authorPreferred = TextRenderer.MeasureText(signatureText.Text, signatureText.Font).Width + 6;
		int githubPreferred = TextRenderer.MeasureText(githubHomeButton.Text, githubHomeButton.Font).Width + 18;
		int githubWidth = Math.Min(githubPreferred, Math.Max(1, availableWidth - 15 - Math.Min(authorPreferred, availableWidth)));
		int authorWidth = Math.Max(1, Math.Min(authorPreferred, availableWidth - 15 - githubWidth));
		int width = Math.Min(availableWidth, authorWidth + 15 + githubWidth);
		signaturePanel.Size = new Size(width, 30);
		signatureText.SetBounds(5, 2, authorWidth, 26);
		githubHomeButton.SetBounds(10 + authorWidth, 2, githubWidth, 26);
		signaturePanel.Location = new Point(Math.Max(anchor.Left + 8, anchor.Right - width - 8),
			Math.Max(anchor.Top, anchor.Bottom - signaturePanel.Height - 4));
		signaturePanel.BringToFront();
	}

	[System.Runtime.InteropServices.DllImport("dwmapi.dll")]
	private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out FrameRect rect, int size);

	[System.Runtime.InteropServices.DllImport("user32.dll")]
	private static extern bool PhysicalToLogicalPointForPerMonitorDPI(IntPtr hwnd, ref Point point);

	private struct FrameRect { public int Left, Top, Right, Bottom; }

	private void FitExtendedWindow()
	{
		Rectangle work = GetAllScreensWorkingArea();
		Bounds = work;
		const int extendedFrameBounds = 9;
		if (DwmGetWindowAttribute(Handle, extendedFrameBounds, out FrameRect visible,
			System.Runtime.InteropServices.Marshal.SizeOf<FrameRect>()) != 0) return;
		Point start = new(visible.Left, visible.Top), end = new(visible.Right, visible.Bottom);
		if (!PhysicalToLogicalPointForPerMonitorDPI(Handle, ref start) ||
			!PhysicalToLogicalPointForPerMonitorDPI(Handle, ref end)) return;
		// WinForms bounds include the invisible resize border. Align the painted edges instead.
		Rectangle outer = Bounds;
		Bounds = Rectangle.FromLTRB(work.Left - Math.Max(0, start.X - outer.Left),
			work.Top - Math.Max(0, start.Y - outer.Top), work.Right + Math.Max(0, outer.Right - end.X),
			work.Bottom + Math.Max(0, outer.Bottom - end.Y));
	}

	private void ToggleScreenMode()
	{
		if (!RequireFeature(AccessShotFeature.ExtendedDesktop)) return;
		bool useAllScreens = !allScreensMode;
		WindowState = FormWindowState.Normal;
		if (useAllScreens)
		{
			allScreensMode = true;
			FitExtendedWindow();
		}
		else
		{
			Bounds = GetPrimaryWorkingArea();
			allScreensMode = false;
			WindowState = FormWindowState.Maximized;
		}
		UpdateScreenModeButton();
		LayoutToolbarHeader();
		LayoutSignaturePanel();
		PositionModeWarning();
		Render();
		SaveDisplayModePreferences();
	}

	private void UpdateScreenModeButton()
	{
		screenModeButton.Configure(allScreensMode ? 1 : 0, dark, neoMode, IsEnglish);
		MarkUpgradeControl(screenModeButton, AccessShotFeature.ExtendedDesktop);
	}

	private void ToggleMove()
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.MoveEntries)) return;
		moveMode = !moveMode;
		if (moveMode)
		{
			deleteMode = false;
			deleteButton.TrashLidOpen = false;
		}
		if (moveButton != null)
		{
			moveButton.Active = moveMode;
		}
		if (deleteModeButton != null)
		{
			deleteModeButton.Active = deleteMode;
		}
		Render();
		UpdateModeHint(showSelectionHelp: true);
	}

	private void ToggleDelete()
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.DeleteEntries)) return;
		deleteMode = !deleteMode;
		deleteButton.TrashLidOpen = deleteMode;
		if (deleteMode)
		{
			moveMode = false;
		}
		if (deleteModeButton != null)
		{
			deleteModeButton.Active = deleteMode;
		}
		if (moveButton != null)
		{
			moveButton.Active = moveMode;
		}
		Render();
		UpdateModeHint(showSelectionHelp: true);
	}

	private void ToggleTheme()
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.LightDarkThemes)) return;
		dark = !dark;
		SaveThemePreference();
		ApplyMainCaption();
		Render();
		UpdateThemeButton(animate: true);
	}

	private void ToggleShootMode() => ShowUpgradePrompt(AccessShotFeature.ShootMode);

	private void ChooseNeoInk() => ShowUpgradePrompt(AccessShotFeature.NeoPalette);

	private void ToggleNeoMode()
	{
		if (!RequireFeature(AccessShotFeature.NeoMode)) return;
		neoMode = !neoMode;
		if (neoMode) neoModeButton?.Parent?.Controls.Add(neoPalette);
		else neoPalette.Parent?.Controls.Remove(neoPalette);
		UpdateUpgradeHints();
		LayoutToolbarHeader();
		if (neoModeButton != null) neoModeButton.Active = neoMode;
		ApplyThemeSurfaces();
		PositionModeWarning();
		ApplyMainCaption();
		canvas.Invalidate();
		SaveDisplayModePreferences();
	}

	private Color CaptionSurface => neoMode || dark ? Color.Black : Color.White;
#if ACCESS_SHOT_GITHUB
	[System.Runtime.InteropServices.DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
#endif
	private Color CaptionInk => neoMode ? NeoTheme.Ink : dark ? NeoTheme.Palette[0] : Color.Black;
	private void ApplyMainCaption()
	{
		if (!IsHandleCreated) return;
		// The compositor supplies its own white caption glyphs unless non-client painting is delegated to the window.
		int renderingPolicy = 1; // DWMNCRP_DISABLED: draw the themed caption in all three modes.
		DwmSetWindowAttribute(Handle, 2, ref renderingPolicy, sizeof(int));
		NeoTheme.ApplyCaption(this, true, CaptionInk, CaptionSurface);
#if !ACCESS_SHOT_GITHUB
		DrawShootCaption();
#endif
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ApplyMainCaption();
	}

	private void UpdateThemeButton(bool animate = false)
	{
		themeButton?.SetThemeSelection(!dark, animate);
	}

	private bool LoadThemePreference()
	{
		try
		{
			if (File.Exists(themeFile)) return JsonSerializer.Deserialize<bool>(ProtectedJsonStore.ReadAndProtectLegacy(themeFile));
		}
		catch { }
		return true;
	}

	private void SaveThemePreference()
	{
		try { WriteAtomically(themeFile, JsonSerializer.Serialize(dark)); }
		catch (Exception exception)
		{
			string message = IsEnglish
				? "The theme changed, but its preference could not be saved.\r\n\r\n" + exception.Message
				: "El tema cambió, pero no se pudo guardar la preferencia.\r\n\r\n" + exception.Message;
			MessageBox.Show(this, message, AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	private void ToggleLanguage()
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.Language)) return;
		language = IsEnglish ? "es" : "en";
		SaveLanguagePreference();
		UpdateLanguageUi();
		Render();
	}

	private string LoadLanguagePreference()
	{
		try
		{
			if (File.Exists(languageFile) && JsonSerializer.Deserialize<string>(ProtectedJsonStore.ReadAndProtectLegacy(languageFile)) == "en")
				return "en";
		}
		catch { }
		return "es";
	}

	private void SaveLanguagePreference()
	{
		try { WriteAtomically(languageFile, JsonSerializer.Serialize(language)); }
		catch { }
	}

	private void UpdateLanguageUi()
	{
		foreach (ActionGroup group in toolbar.Controls.OfType<ActionGroup>())
		{
			group.Caption = T(group.SpanishCaption);
			foreach (ActionTile button in group.Buttons.Controls.OfType<ActionTile>())
			{
				button.IsEnglish = IsEnglish;
				button.Title = T(button.SpanishTitle);
			}
		}
		neoPalette.AccessibleName = IsEnglish ? "NEO themes" : "Temas NEO";
		neoPalette.Text = string.Join("\n", (IsEnglish ? "NEO THEMES" : "TEMAS NEO").ToCharArray());
		languageTile.IsEnglish = IsEnglish;
		UpdateScreenModeButton();
		optionsHint.Text = T("Opciones = Ctrl + O");
		LayoutHeaderUtilities();
		UpdateUpgradeHints();
		LayoutCanvasHeaderCaption();
		backupButton.AccessibleName = T("Crear copia de seguridad del JSON");
		backupTip.SetToolTip(backupButton, backupButton.AccessibleName);
		githubHomeButton.AccessibleName = T("Abrir HOME de GitHub de SenecaDPJ");
		UpdateModeHint();
		UpdateOffscreenNotice();
	}

	private void UpdateSignatureTheme()
	{
		bool fullShoot = FullShootMode;
		Color color = fullShoot ? VisualDesign.ShootSurface(dark, neoMode) : neoMode ? NeoTheme.Surface : VisualDesign.CanvasFill(dark);
		Color color2 = neoMode ? NeoTheme.Ink : dark ? Color.Yellow : VisualDesign.SignatureBlue;
		signaturePanel.BackColor = color;
		signatureText.ForeColor = color2;
		githubHomeButton.BackColor = color;
		githubHomeButton.SurfaceColor = color;
		githubHomeButton.AccentColor = color2;
		githubHomeButton.Neo = neoMode;
		githubHomeButton.TransparentSurface = false;
	}

	private void ApplyThemeSurfaces()
	{
		bool canvasShoot = shootModeState == ShootModeCanvas;
		bool fullShoot = FullShootMode;
		bool transparentCanvas = canvasShoot || fullShoot;
		Color interfaceSurface = fullShoot ? DesktopKey : neoMode ? NeoTheme.Surface : VisualDesign.CanvasFill(dark);
		Color toolbarSurface = fullShoot ? DesktopKey : neoMode ? NeoTheme.Surface : VisualDesign.ToolbarFill(dark);
		Color canvasSurface = transparentCanvas ? DesktopKey : interfaceSurface;
		Color transparencyKey = transparentCanvas ? DesktopKey : Color.Empty;
		if (TransparencyKey != transparencyKey) TransparencyKey = transparencyKey;
		// Windows routes clicks through color-keyed pixels. Keep the overlay visible when the target takes focus.
		if (TopMost != transparentCanvas) TopMost = transparentCanvas;
#if !ACCESS_SHOT_GITHUB
		QueueShootRegion();
#endif
		BackColor = interfaceSurface;
		headerPanel.BackColor = toolbarSurface;
		toolbar.BackColor = toolbarSurface;
		headerUtilities.BackColor = toolbarSurface;
		canvas.BackColor = canvasSurface;
		neoPalette.ForeColor = neoPalette.FlatAppearance.BorderColor = NeoTheme.Ink;
		backupButton.BackColor = headerUtilities.BackColor;
		backupButton.ForeColor = neoMode ? NeoTheme.Ink : dark ? Color.FromArgb(25, 132, 73) : Color.FromArgb(0, 108, 132);
		backupButton.FlatAppearance.BorderColor = backupButton.ForeColor;
		backupButton.SetHoverPalette(dark, neoMode, fullShoot);
		optionsHint.Neo = neoMode;
		optionsHint.SetVisualMode(dark, neoMode, fullShoot);
		optionsHint.ForeColor = neoMode ? NeoTheme.Ink : dark ? Color.FromArgb(190, 205, 220) : Color.FromArgb(50, 60, 75);
		LayoutHeaderUtilities();
		languageTile.SetTheme(dark, neoMode, fullShoot);
		UpdateScreenModeButton();
		foreach (ActionGroup group in toolbar.Controls.OfType<ActionGroup>()) group.SetTheme(dark, neoMode, fullShoot);
		modeWarning.SetSurfaceColor(canvasSurface, neoMode);
		selectionHelp.SetNeo(neoMode);
		offscreenNotice.BorderStyle = neoMode || fullShoot ? BorderStyle.None : BorderStyle.FixedSingle;
		offscreenNotice.BackColor = fullShoot ? VisualDesign.ShootSurface(dark, neoMode) : interfaceSurface;
		offscreenText.ForeColor = neoMode ? NeoTheme.Ink : VisualDesign.ThemeText(dark);
		closeNotice.BackColor = fullShoot ? VisualDesign.ShootSurface(dark, neoMode) : neoMode ? NeoTheme.Surface : dark ? Color.FromArgb(45, 55, 70) : Color.FromArgb(215, 225, 234);
		closeNotice.ForeColor = neoMode && closeNoticeHovered ? NeoTheme.Surface : offscreenText.ForeColor;
		closeNotice.FlatAppearance.BorderColor = offscreenText.ForeColor;
		closeNotice.FlatAppearance.BorderSize = neoMode ? 1 : 0;
		closeNotice.FlatAppearance.MouseOverBackColor = fullShoot ? VisualDesign.ShootSurface(dark, neoMode) : neoMode ? NeoTheme.HoverInk : Color.Empty;
		closeNotice.FlatAppearance.MouseDownBackColor = fullShoot ? VisualDesign.ShootSurface(dark, neoMode) : neoMode ? NeoTheme.HoverInk : Color.Empty;
		headerPanel.Invalidate();
		toolbar.Invalidate();
		offscreenNotice.Invalidate();
		UpdateSignatureTheme();
		LayoutCanvasHeaderCaption();
		UpdateUpgradeHints();
	}

	private void OpenGitHubHome()
	{
		Open(new Entry
		{
			Kind = EntryKind.Url,
			Target = "https://github.com/SenecaDPJ"
		});
	}

	private static string EditionWindowTitle(string title) => $"{title} · {FeaturePolicy.EditionName}";

	private void UpdateModeHint(bool showSelectionHelp = false)
	{
		canvas.Cursor = (moveMode ? Cursors.SizeAll : (deleteMode ? Cursors.No : Cursors.Default));
		string title = moveMode ? T(AppDisplayName + " — Modo mover") : deleteMode ? T(AppDisplayName + " — Modo eliminar") : T(AppDisplayName);
		Text = EditionWindowTitle(title);
		modeWarning.SetMode(moveMode, deleteMode, IsEnglish, canvas.BackColor);
		selectionHelp.SetLanguage(IsEnglish);
		if (!moveMode && !deleteMode) selectionHelp.Dismiss();
		PositionModeWarning();
		if (showSelectionHelp && (moveMode || deleteMode))
		{
			selectionHelp.ShowBriefly();
			selectionHelp.BringToFront();
			PositionOffscreenNotice();
		}
		PositionOffscreenNotice();
	}

	private void LoadPreferences()
	{
		try { if (File.Exists(preferencesFile)) backupDirectory = JsonSerializer.Deserialize<string>(ProtectedJsonStore.ReadAndProtectLegacy(preferencesFile)) ?? ""; } catch { backupDirectory = ""; }
	}

	private void LoadDisplayModePreferences()
	{
		try
		{
			if (!File.Exists(displayModesFile)) return;
			storedDisplayModePreferences = JsonSerializer.Deserialize<DisplayModePreferences>(ProtectedJsonStore.ReadAndProtectLegacy(displayModesFile));
			DisplayModePreferences? saved = storedDisplayModePreferences;
			if (saved == null) return;
			shootModeState = FeaturePolicy.Allows(AccessShotFeature.ShootMode)
				&& saved.ShootModeState is ShootModeCanvas or ShootModeFull ? saved.ShootModeState : ShootModeOff;
			neoMode = FeaturePolicy.Allows(AccessShotFeature.NeoMode) && saved.NeoMode;
			if (FeaturePolicy.Allows(AccessShotFeature.NeoPalette)) NeoTheme.SelectInk(saved.NeoInk);
			allScreensMode = FeaturePolicy.Allows(AccessShotFeature.ExtendedDesktop) && saved.AllScreensMode;
			layoutMode = FeaturePolicy.Allows(AccessShotFeature.ToolbarPosition)
				&& saved.ToolbarPosition is >= 0 and <= 2 ? saved.ToolbarPosition : 1;
			panelFolded = FeaturePolicy.Allows(AccessShotFeature.ToolbarFolding) && saved.ToolbarFolded;
			optionsOpen = FeaturePolicy.Allows(AccessShotFeature.ToolbarFolding) && saved.ToolbarOptionsOpen;
			createOpen = FeaturePolicy.Allows(AccessShotFeature.ToolbarFolding) && saved.ToolbarCreateOpen;
			modesOpen = FeaturePolicy.Allows(AccessShotFeature.ToolbarFolding) && saved.ToolbarModesOpen;
		}
		catch
		{
			shootModeState = ShootModeOff;
			neoMode = false;
			allScreensMode = false;
			layoutMode = 1;
			panelFolded = optionsOpen = createOpen = modesOpen = false;
		}
	}

	private void SaveDisplayModePreferences()
	{
#if ACCESS_SHOT_FREE
		return;
#else
		bool canSave = FeaturePolicy.Allows(AccessShotFeature.ShootMode)
			|| FeaturePolicy.Allows(AccessShotFeature.NeoMode)
			|| FeaturePolicy.Allows(AccessShotFeature.NeoPalette)
			|| FeaturePolicy.Allows(AccessShotFeature.ExtendedDesktop)
			|| FeaturePolicy.Allows(AccessShotFeature.ToolbarPosition)
			|| FeaturePolicy.Allows(AccessShotFeature.ToolbarFolding);
		if (!canSave) return;
		try
		{
			// Keep locked-tier values and unknown JSON fields intact; update only
			// preferences that this build is allowed to change.
			DisplayModePreferences saved = storedDisplayModePreferences ?? new DisplayModePreferences();
			if (FeaturePolicy.Allows(AccessShotFeature.ShootMode)) saved.ShootModeState = shootModeState;
			if (FeaturePolicy.Allows(AccessShotFeature.NeoMode)) saved.NeoMode = neoMode;
			if (FeaturePolicy.Allows(AccessShotFeature.NeoPalette)) saved.NeoInk = NeoTheme.Ink.ToArgb();
			if (FeaturePolicy.Allows(AccessShotFeature.ExtendedDesktop)) saved.AllScreensMode = allScreensMode;
			if (FeaturePolicy.Allows(AccessShotFeature.ToolbarPosition)) saved.ToolbarPosition = layoutMode;
			if (FeaturePolicy.Allows(AccessShotFeature.ToolbarFolding))
			{
				saved.ToolbarFolded = panelFolded;
				saved.ToolbarCreateOpen = createOpen;
				saved.ToolbarModesOpen = modesOpen;
				saved.ToolbarOptionsOpen = optionsOpen;
			}
			WriteAtomically(displayModesFile, JsonSerializer.Serialize(saved, new JsonSerializerOptions { WriteIndented = true }));
			storedDisplayModePreferences = saved;
		}
		catch (Exception exception)
		{
			string message = IsEnglish
				? "The display mode changed, but its preference could not be saved.\r\n\r\n" + exception.Message
				: "El modo de pantalla cambió, pero no se pudo guardar la preferencia.\r\n\r\n" + exception.Message;
			MessageBox.Show(this, message, AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
#endif
	}

	private void SavePreferences()
	{
		WriteAtomically(preferencesFile, JsonSerializer.Serialize(backupDirectory));
	}

	private void ProtectLegacySidecars()
	{
		string[] sidecars = { dataFile + ".tmp", undoFile + ".tmp", preferencesFile + ".tmp", displayModesFile + ".tmp", languageFile + ".tmp", themeFile + ".tmp", dataFile + ".pre-2.15.bak" };
		foreach (string path in sidecars)
		{
			try { ProtectedJsonStore.ProtectExistingLegacy(path); }
			catch { legacySidecarProtectionFailed = true; legacySidecarFailurePath ??= path; }
		}
	}

	private DialogResult ShowOwnedPopup(Form dialog)
	{
		dialog.TopMost = TopMost;
		return dialog.ShowDialog(this);
	}

	private DialogResult ShowAppDialog(Form dialog, Color? neoAccent = null)
	{
		if (neoMode)
		{
			Color accent = neoAccent ?? NeoTheme.Ink;
			if (dialog is ColorPaletteDialog)
			{
				// The palette owns colored swatches and its preview; only theme its title bar.
				dialog.HandleCreated += (_, _) => NeoTheme.ApplyCaption(dialog, true, accent);
				NeoTheme.ApplyCaption(dialog, true, accent);
			}
			else NeoTheme.ApplyDialog(dialog, accent);
			foreach (Button upgradeButton in dialog.Controls.OfType<Button>().Where(button => button.Tag is AccessShotFeature))
				MarkUpgradeControl(upgradeButton, (AccessShotFeature)upgradeButton.Tag!);
		}
		return ShowOwnedPopup(dialog);
	}

	private void StyleEditor(Form dialog, Color accent)
	{
		Color surface = dark ? Color.FromArgb(20, 24, 30) : Color.FromArgb(243, 246, 249);
		Color face = dark ? Color.FromArgb(33, 40, 50) : Color.White;
		Color ink = dark ? Color.WhiteSmoke : Color.FromArgb(25, 38, 53);
		dialog.BackColor = surface;
		dialog.ForeColor = ink;
		dialog.HandleCreated += (_, _) => NeoTheme.ApplyCaption(dialog, true, ink, surface);
		void Style(Control parent)
		{
			foreach (Control control in parent.Controls)
			{
				control.ForeColor = ink;
				if (control is Button button)
				{
					button.UseVisualStyleBackColor = false;
					button.FlatStyle = FlatStyle.Flat;
					button.BackColor = face;
					button.FlatAppearance.BorderColor = accent;
					button.FlatAppearance.MouseOverBackColor = dark ? ControlPaint.DarkDark(accent) : ControlPaint.LightLight(accent);
					button.Cursor = Cursors.Hand;
				}
				else control.BackColor = control is TextBoxBase || control is ComboBox ? face : surface;
				if (control.HasChildren) Style(control);
			}
		}
		Style(dialog);
	}

	private void OpenOptions()
	{
		using Form dialog = new Form { Text = T("Opciones de AccesShot"), Width = 500, Height = 330, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false };
		Label title = new Label { Text = T(AppDisplayName), Left = 18, Top = 14, Width = 440, Height = 28, Font = new Font("Segoe UI", 13f, FontStyle.Bold) };
		Label help = new Label { Text = T("En MOVER o ELIMINAR, arrastra en el lienzo para seleccionar un grupo.\r\nCtrl + clic añade o quita un objeto. Ctrl + O abre estas opciones.\r\nLa recuperación cubre la última edición."), Left = 20, Top = 52, Width = 445, Height = 64 };
		Label folder = new Label { Text = BackupFolderLabel(), Left = 20, Top = 120, Width = 445, Height = 38, AutoEllipsis = true };
		Button undo = new Button { Text = T("Deshacer última acción"), Left = 20, Top = 170, Width = 210, Height = 34, Enabled = UndoAvailable() };
		Button backup = new Button { Text = T("Crear copia ahora"), Left = 245, Top = 170, Width = 210, Height = 34 };
		Button choose = new Button { Text = T("Cambiar carpeta de copias…"), Left = 20, Top = 214, Width = 210, Height = 34 };
		Button restore = new Button { Text = T("Restaurar una copia…"), Left = 245, Top = 214, Width = 210, Height = 34 };
		Button close = new Button { Text = T("Cerrar"), Left = 360, Top = 258, Width = 95, Height = 30, DialogResult = DialogResult.Cancel };
		undo.Click += delegate { UndoLastAction(); undo.Enabled = UndoAvailable(); };
		backup.Click += delegate { CreateBackup(); folder.Text = BackupFolderLabel(); };
		choose.Click += delegate { if (ChooseBackupFolder()) folder.Text = BackupFolderLabel(); };
		restore.Click += delegate { RestoreBackup(); undo.Enabled = UndoAvailable(); };
		dialog.Controls.AddRange(new Control[] { title, help, folder, undo, backup, choose, restore, close }); dialog.CancelButton = close;
		if (!neoMode) StyleEditor(dialog, Color.SteelBlue);
		ShowAppDialog(dialog);
	}

	private string BackupFolderLabel() => T("Carpeta de copias: ") + (string.IsNullOrWhiteSpace(backupDirectory) ? T("(elige una al crear la primera copia)") : backupDirectory);

	private bool ChooseBackupFolder()
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.BackupAndRestore)) return false;
		using FolderBrowserDialog dialog = new FolderBrowserDialog { Description = T("Elige dónde guardar las copias JSON de AccesShot"), UseDescriptionForTitle = true, ShowNewFolderButton = true };
		if (Directory.Exists(backupDirectory)) dialog.SelectedPath = backupDirectory;
		if (dialog.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath)) return false;
		backupDirectory = dialog.SelectedPath; SavePreferences(); return true;
	}

	private void CreateBackup()
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.BackupAndRestore)) return;
		backupButton.SetSaving(true);
		try
		{
			if (string.IsNullOrWhiteSpace(backupDirectory) || !Directory.Exists(backupDirectory)) if (!ChooseBackupFolder()) return;
			if (!Save()) return;
			string payload = SerializeConfiguration(); string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
			string path = Path.Combine(backupDirectory, $"AccesShot-config-{stamp}.json"); int suffix = 1;
			while (File.Exists(path)) path = Path.Combine(backupDirectory, $"AccesShot-config-{stamp}-{suffix++:00}.json");
			WriteAtomically(path, payload);
			if (ProtectedJsonStore.ReadText(path) != payload) throw new IOException(T("La verificación de la copia no coincide."));
			if (MessageBox.Show(this, T("Copia de seguridad guardada correctamente. ¿Abrir la carpeta?"), AppDisplayName, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
				Process.Start(new ProcessStartInfo { FileName = backupDirectory, UseShellExecute = true });
		}
		catch (Exception ex) { MessageBox.Show(this, F("No se pudo crear la copia: {0}", T(ex.Message)), AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Error); }
		finally { backupButton.SetSaving(false); }
	}

	private void RestoreBackup()
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.BackupAndRestore)) return;
		using OpenFileDialog dialog = new OpenFileDialog { Filter = T("Copias JSON de AccesShot (*.json)|*.json|Todos los archivos (*.*)|*.*"), Title = T("Restaurar copia de AccesShot") };
		if (dialog.ShowDialog(this) != DialogResult.OK) return;
		try
		{
			string payload = ProtectedJsonStore.ReadImportText(dialog.FileName);
			List<Entry> restored = JsonSerializer.Deserialize<List<Entry>>(payload) ?? throw new InvalidDataException(T("El archivo no contiene una lista de objetos."));
			if (restored.Any(entry => entry.Width < 1 || entry.Height < 1 || !Enum.IsDefined(entry.Kind))) throw new InvalidDataException(T("La copia contiene objetos con datos no válidos."));
			string before = SerializeConfiguration();
			if (MessageBox.Show(this, F("La copia contiene {0} objetos. Se guardará el estado actual como recuperación. ¿Restaurar?", restored.Count), T("Restaurar copia"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
			WriteAtomically(dataFile, payload); LoadEntries();
			try { WriteUndoRecord(before, SerializeConfiguration()); }
			catch { WriteAtomically(dataFile, before); LoadEntries(); throw; }
			Render();
		}
		catch (Exception ex) { MessageBox.Show(this, F("No se pudo restaurar la copia: {0}", T(ex.Message)), AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Error); }
	}

	private void LoadEntries()
	{
		entries.Clear(); selectedEntries.Clear(); selected = null;
		storageLoadBlocked = false;
		try
		{
			if (!File.Exists(dataFile))
			{
				string? initialLayoutPayload = ReadInitialLayoutPayload();
				if (initialLayoutPayload != null)
				{
					List<Entry>? initialLayout = null;
					try { initialLayout = JsonSerializer.Deserialize<List<Entry>>(initialLayoutPayload); } catch (JsonException) { }
					if (initialLayout != null && initialLayout.Count > 0 && initialLayout.All(entry => Enum.IsDefined(entry.Kind) && entry.Width > 0 && entry.Height > 0))
					{
						WriteAtomically(dataFile, initialLayoutPayload);
						entries.AddRange(initialLayout);
						StylePolicy.Load(this, initialLayoutPayload);
					}
					else entries.AddRange(CreateStarterEntries());
				}
				else entries.AddRange(CreateStarterEntries());
			}
			else
			{
				string storedPayload = ProtectedJsonStore.ReadAndProtectLegacy(dataFile);
				entries.AddRange(JsonSerializer.Deserialize<List<Entry>>(storedPayload) ?? new List<Entry>());
				StylePolicy.Load(this, storedPayload);
				foreach (Entry entry in entries)
				{
					if (string.IsNullOrWhiteSpace(entry.Id)) entry.Id = Guid.NewGuid().ToString("N");
					if (entry.Width < 90) entry.Width = 160;
					if (entry.Height < 50) entry.Height = 78;
					if (entry.FontSize < 8) entry.FontSize = 20;
					if (entry.Orientation is not (0 or 90 or 180 or 270)) entry.Orientation = 0;
				}
			}
		}
		catch (Exception ex) { storageLoadBlocked = true; MessageBox.Show(this, F("No se pudieron cargar los accesos: {0}", T(ex.Message)), AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
		AccessShotVisuals.Load(this, T);
		lastSavedConfiguration = File.Exists(dataFile) ? SerializeConfiguration() : null;
		lastDiskSnapshot = null;
		if (File.Exists(dataFile) && !storageLoadBlocked)
		{
			try { lastDiskSnapshot = ProtectedJsonStore.ReadAndProtectLegacy(dataFile); }
			catch { storageLoadBlocked = true; }
		}
	}

	private static string? ReadInitialLayoutPayload()
	{
		string initialLayoutPath = Path.Combine(AppContext.BaseDirectory, "assets", "initial-layout.json");
		if (File.Exists(initialLayoutPath)) return File.ReadAllText(initialLayoutPath);

		using Stream? resource = typeof(MainForm).Assembly.GetManifestResourceStream("AccessShot.InitialLayout.json");
		if (resource == null) return null;
		using StreamReader reader = new(resource, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
		return reader.ReadToEnd();
	}

	private IEnumerable<Entry> CreateStarterEntries()
	{
		// Fallback examples if the packaged initial layout is unavailable.
		yield return new Entry { Id = "aef45de68efc4357a53895ccf314655f", Kind = EntryKind.Label, Title = "MIS ACCESOS", X = 24, Y = 24, Width = 180, Height = 56, FontSize = 18 };
		yield return new Entry { Id = "defa01b27b2448f39953031305b678c7", Kind = EntryKind.Url, Title = "AccesShot en GitHub", Target = "https://github.com/SenecaDPJ/AccesShot", X = 24, Y = 106, Width = 190, Height = 56, FontSize = 14 };
		yield return new Entry { Id = "f53634c442eb43848b48c98a239c1c9a", Kind = EntryKind.Label, Title = "ETIQUETA DE EJEMPLO", X = 1172, Y = 92, Width = 90, Height = 50, FontSize = 11 };
		yield return new Entry { Id = "76740506ff2a46a79855b976ad6d27b5", Kind = EntryKind.Url, Title = "URL DE EJEMPLO", Target = "https://example.com", X = 1200, Y = 23, Width = 90, Height = 50, FontSize = 11 };
	}

	private static bool IsCanvasHeading(Entry item) => item.Id == CanvasHeadingEntryId;

	private string DisplayEntryTitle(Entry entry)
	{
		if (string.IsNullOrEmpty(entry.Id) || !StarterTitles.TryGetValue(entry.Id, out (string Spanish, string English) titles)) return entry.Title;
		if (entry.Title != titles.Spanish && entry.Title != titles.English) return entry.Title;
		return IsEnglish ? titles.English : titles.Spanish;
	}

	private void Reload()
	{
		if (MessageBox.Show(this, T("Se volverán a cargar los accesos guardados. ¿Continuar?"), T("Recargar AccesShot"), MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
		{
			selected = null;
			LoadEntries();
			Render();
		}
	}

	internal bool Save()
	{
		try
		{
			if (storageLoadBlocked) throw new IOException(T("No se puede guardar porque no se pudo cargar la configuración almacenada."));
			Directory.CreateDirectory(Path.GetDirectoryName(dataFile)!);
			string payload = SerializeConfiguration();
			if (File.Exists(dataFile) && lastDiskSnapshot != null && ProtectedJsonStore.ReadAndProtectLegacy(dataFile) != lastDiskSnapshot)
				throw new IOException(T("El archivo de configuración cambió fuera de AccesShot. Recarga la configuración antes de guardar para no sobrescribir ese cambio."));
			if (File.Exists(dataFile) && lastDiskSnapshot != null && lastDiskSnapshot != payload)
			{
				string migrationBackup = dataFile + ".pre-2.15.bak";
				if (!File.Exists(migrationBackup)) WriteAtomically(migrationBackup, lastDiskSnapshot);
			}
			if (lastSavedConfiguration != null && lastSavedConfiguration != payload) WriteUndoRecord(lastSavedConfiguration, payload);
			WriteAtomically(dataFile, payload);
			lastSavedConfiguration = payload; lastDiskSnapshot = ProtectedJsonStore.ReadText(dataFile);
			return true;
		}
		catch (Exception ex) { MessageBox.Show(this, F("No se pudieron guardar los accesos: {0}", T(ex.Message)), AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Error); return false; }
	}

	private string SerializeConfiguration() => StylePolicy.Serialize(this);

	private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

	private static void WriteAtomically(string path, string content)
	{
		ProtectedJsonStore.WriteAtomically(path, content);
	}

	private void WriteUndoRecord(string previousPayload, string resultingPayload)
	{
		var record = new UndoRecord { Payload = previousPayload, ResultHash = Hash(resultingPayload) };
		WriteAtomically(undoFile, JsonSerializer.Serialize(record, new JsonSerializerOptions { WriteIndented = true }));
	}

	private bool UndoAvailable()
	{
		try
		{
			if (!File.Exists(undoFile)) return false;
			UndoRecord? record = JsonSerializer.Deserialize<UndoRecord>(ProtectedJsonStore.ReadAndProtectLegacy(undoFile));
			return record != null && record.ResultHash == Hash(SerializeConfiguration());
		}
		catch { return false; }
	}

	private void UndoLastAction()
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.Undo)) return;
		try
		{
			if (!UndoAvailable()) { MessageBox.Show(this, T("La recuperación ya no coincide con la configuración actual."), AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
			UndoRecord record = JsonSerializer.Deserialize<UndoRecord>(ProtectedJsonStore.ReadAndProtectLegacy(undoFile))!;
			WriteAtomically(dataFile, record.Payload); File.Delete(undoFile); LoadEntries(); Render();
		}
		catch (Exception ex) { MessageBox.Show(this, F("No se pudo recuperar la última acción: {0}", T(ex.Message)), AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Error); }
	}

	private void EditEntry(EntryKind kind, Entry? existing = null)
	{
		if (existing == null && !FeaturePolicy.Allows(AccessShotFeature.CreateEntries)) return;
		if (existing != null && !FeaturePolicy.Allows(AccessShotFeature.EditEntries)) return;
		int clientHeight = kind switch
		{
			EntryKind.Url => 370,
			EntryKind.Application => 310,
			EntryKind.Label when existing == null => 220,
			_ => 176
		};
		using Form dialog = new()
		{
			Text = existing == null ? NewEntryTitle(kind) : T("Editar acceso"),
			ClientSize = new Size(560, clientHeight),
			StartPosition = FormStartPosition.CenterParent,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = false,
			AutoScaleMode = AutoScaleMode.Dpi,
			Font = new Font("Segoe UI", 9.5f)
		};

		Label nameLabel = new()
		{
			Text = T("Nombre:"),
			Location = new Point(24, 22),
			Size = new Size(512, 22)
		};
		TextBox title = new()
		{
			Location = new Point(24, 46),
			Size = new Size(512, 30),
			Text = existing == null ? string.Empty : DisplayEntryTitle(existing)
		};
		dialog.Controls.Add(nameLabel);
		dialog.Controls.Add(title);

		TextBox? target = null;
		UrlInput? urlInput = null;
		ComboBox? browserProfile = null;
		ComboBox? orientation = null;
		Label? profileHint = null;

		if (kind == EntryKind.Url)
		{
			dialog.Controls.Add(new Label { Text = T("URL:"), Location = new Point(24, 91), Size = new Size(512, 22) });
			urlInput = new UrlInput(existing?.Target ?? string.Empty, T("URL:"), T("Prefijos de URL"), neoMode,
				neoMode ? NeoTheme.UrlAccent : null);
			urlInput.SetBounds(24, 115, 512, 30);
			dialog.Controls.Add(urlInput);

			dialog.Controls.Add(new Label { Text = T("Perfil del navegador:"), Location = new Point(24, 158), Size = new Size(512, 22) });
			if (FeaturePolicy.Allows(AccessShotFeature.BrowserProfileManagement))
			{
				// Keep the profile label on its own line so it never collides with the selector.
				browserProfile = new ComboBox
				{
					Location = new Point(24, 182),
					Size = new Size(512, 30),
					DropDownStyle = ComboBoxStyle.DropDownList
				};
				browserProfile.Items.Add(T("Navegador predeterminado"));
				List<BrowserProfile> profiles = BrowserProfiles.Discover();
				foreach (BrowserProfile profile in profiles) browserProfile.Items.Add(profile);
				int selectedIndex = 0;
				if (!string.IsNullOrWhiteSpace(existing?.BrowserId) && !string.IsNullOrWhiteSpace(existing.BrowserProfileDirectory))
				{
					selectedIndex = profiles.FindIndex(profile => profile.BrowserId == existing.BrowserId
						&& profile.DirectoryId == existing.BrowserProfileDirectory) + 1;
					if (selectedIndex == 0)
					{
						browserProfile.Items.Add(new BrowserProfile(existing.BrowserId, existing.BrowserProfileDirectory, T("Perfil no encontrado")));
						selectedIndex = browserProfile.Items.Count - 1;
					}
				}
				browserProfile.SelectedIndex = selectedIndex;
				dialog.Controls.Add(browserProfile);
				profileHint = new Label
				{
					Text = selectedIndex > profiles.Count ? T("El perfil guardado ya no aparece en el equipo. Se conservará mientras no lo cambies.")
						: T("Con un perfil, deja la URL vacía para abrir una pestaña nueva."),
					Location = new Point(24, 218),
					Size = new Size(512, 46),
					AutoEllipsis = true
				};
				dialog.Controls.Add(profileHint);
			}
			else
			{
				Button browserProfileUpgrade = new()
				{
					Text = T("Perfil de navegador · PRO"),
					Location = new Point(24, 182),
					Size = new Size(512, 30),
					Tag = AccessShotFeature.BrowserProfileManagement
				};
				browserProfileUpgrade.Click += (_, _) => ShowUpgradePrompt(AccessShotFeature.BrowserProfileManagement, dialog);
				dialog.Controls.Add(browserProfileUpgrade);
				profileHint = new Label
				{
					Text = T("Perfiles del navegador incluidos en PRO."),
					Location = new Point(24, 218),
					Size = new Size(512, 46),
					AutoEllipsis = true
				};
				dialog.Controls.Add(profileHint);
			}
		}
		else if (kind == EntryKind.Application)
		{
			dialog.Controls.Add(new Label { Text = T("Archivo:"), Location = new Point(24, 96), Size = new Size(512, 22) });
			target = new TextBox
			{
				Location = new Point(24, 120),
				Size = new Size(414, 30),
				Text = existing?.Target ?? string.Empty
			};
			dialog.Controls.Add(target);
			Button browse = new() { Text = T("Examinar…"), Location = new Point(446, 118), Size = new Size(90, 32) };
			browse.Click += (_, _) =>
			{
				using OpenFileDialog picker = new()
				{
					Filter = T("Aplicaciones y accesos|*.exe;*.lnk;*.bat;*.cmd|Todos los archivos|*.*")
				};
				if (picker.ShowDialog(dialog) != DialogResult.OK) return;
				target.Text = picker.FileName;
				if (string.IsNullOrWhiteSpace(title.Text)) title.Text = Path.GetFileNameWithoutExtension(picker.FileName);
			};
			dialog.Controls.Add(browse);
		}
		else if (kind == EntryKind.Label && existing == null)
		{
			dialog.Controls.Add(new Label { Text = T("Disposición:"), Location = new Point(24, 96), Size = new Size(512, 22) });
			if (FeaturePolicy.Allows(AccessShotFeature.Rotation))
			{
				orientation = new ComboBox
				{
					Location = new Point(24, 120),
					Size = new Size(220, 30),
					DropDownStyle = ComboBoxStyle.DropDownList
				};
				orientation.Items.AddRange(new object[] { T("Horizontal"), T("Vertical") });
				orientation.SelectedIndex = 0;
				dialog.Controls.Add(orientation);
			}
			else
			{
				Button rotationUpgrade = new()
				{
					Text = T("Disposición · PRO"),
					Location = new Point(24, 120),
					Size = new Size(220, 30),
					Tag = AccessShotFeature.Rotation
				};
				rotationUpgrade.Click += (_, _) => ShowUpgradePrompt(AccessShotFeature.Rotation, dialog);
				dialog.Controls.Add(rotationUpgrade);
			}
		}

		int buttonTop = clientHeight - 54;
		Button accept = new() { Text = T("Aceptar"), Location = new Point(348, buttonTop), Size = new Size(90, 34) };
		Button cancel = new() { Text = T("Cancelar"), Location = new Point(446, buttonTop), Size = new Size(90, 34), DialogResult = DialogResult.Cancel };
		dialog.Controls.Add(accept);
		dialog.Controls.Add(cancel);
		dialog.AcceptButton = accept;
		dialog.CancelButton = cancel;

		Color dialogAccent = NeoTheme.GetEntryAccent(kind);
		if (kind == EntryKind.Application && target != null)
		{
			Action<Form>? preparePicker = neoMode ? picker => NeoTheme.ApplyDialog(picker, dialogAccent) : null;
			WindowsAppsPicker.Attach(dialog, title, target, dark, T, preparePicker);
		}

		accept.Click += (_, _) =>
		{
			string targetText = (urlInput?.Address ?? target?.Text ?? string.Empty).Trim();
			if (string.IsNullOrWhiteSpace(title.Text))
			{
				ShowEntryNotice(kind, T("Indica un nombre."));
				return;
			}
			if (kind == EntryKind.Application && (target == null || !AppTargets.Exists(target.Text)))
			{
				ShowEntryNotice(kind, T("Selecciona un archivo existente o una app instalada de Windows."));
				return;
			}
			bool savedProfileOnlyUrl = existing != null && !FeaturePolicy.Allows(AccessShotFeature.BrowserProfileManagement)
				&& string.IsNullOrWhiteSpace(existing.Target)
				&& !string.IsNullOrWhiteSpace(existing.BrowserId)
				&& !string.IsNullOrWhiteSpace(existing.BrowserProfileDirectory);
			if (kind == EntryKind.Url && !IsValidHttpUrl(targetText)
				&& !(string.IsNullOrWhiteSpace(targetText)
					&& (browserProfile?.SelectedItem is BrowserProfile || savedProfileOnlyUrl)))
			{
				ShowEntryNotice(kind, T("Introduce una dirección HTTP o HTTPS válida, o selecciona un perfil para abrir una pestaña nueva."));
				return;
			}

			Entry entry = existing ?? new Entry
			{
				Kind = kind,
				X = 24 + entries.Count % 6 * 170,
				Y = 24 + entries.Count / 6 * 90
			};
			string oldTitle = entry.Title;
			string oldTarget = entry.Target;
			string? oldBrowserId = entry.BrowserId;
			string? oldProfileDirectory = entry.BrowserProfileDirectory;
			int oldOrientation = entry.Orientation;
			string editedTitle = title.Text.Trim();
			if (existing == null || editedTitle != DisplayEntryTitle(existing)) entry.Title = editedTitle;
			entry.Target = targetText;
			if (FeaturePolicy.Allows(AccessShotFeature.BrowserProfileManagement))
			{
				BrowserProfile? selectedProfile = browserProfile?.SelectedItem as BrowserProfile;
				entry.BrowserId = selectedProfile?.BrowserId;
				entry.BrowserProfileDirectory = selectedProfile?.DirectoryId;
			}
			if (orientation != null) entry.Orientation = orientation.SelectedIndex == 1 ? 90 : 0;
			if (existing == null) entries.Add(entry);
			if (!Save())
			{
				if (existing == null) entries.Remove(entry);
				else
				{
					entry.Title = oldTitle;
					entry.Target = oldTarget;
					entry.BrowserId = oldBrowserId;
					entry.BrowserProfileDirectory = oldProfileDirectory;
					entry.Orientation = oldOrientation;
				}
				Render();
				return;
			}
			selectedEntries.Clear();
			selectedEntries.Add(entry);
			selected = entry;
			Render();
			dialog.DialogResult = DialogResult.OK;
			dialog.Close();
		};

		if (!neoMode) StyleEditor(dialog, dialogAccent);
		foreach (Button upgradeButton in dialog.Controls.OfType<Button>().Where(button => button.Tag is AccessShotFeature))
			MarkUpgradeControl(upgradeButton, (AccessShotFeature)upgradeButton.Tag!);
		ShowAppDialog(dialog, neoMode ? dialogAccent : null);
	}

	private string NewEntryTitle(EntryKind kind) => T(kind switch
	{
		EntryKind.Application => "Nueva Aplicación",
		EntryKind.Url => "Nueva URL",
		EntryKind.Label => "Nueva Etiqueta",
		_ => "Nuevo acceso"
	});

	private void ShowEntryNotice(EntryKind kind, string message)
	{
		using Form notice = new()
		{
			Text = NewEntryTitle(kind),
			ClientSize = new Size(440, 148),
			StartPosition = FormStartPosition.CenterParent,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = false
		};
		Label content = new() { Text = message, Location = new Point(20, 18), Size = new Size(400, 68) };
		Button accept = new() { Text = T("Aceptar"), Location = new Point(330, 98), Size = new Size(90, 32), DialogResult = DialogResult.OK };
		notice.Controls.Add(content);
		notice.Controls.Add(accept);
		notice.AcceptButton = accept;
		ShowAppDialog(notice, neoMode ? NeoTheme.GetEntryAccent(kind) : null);
	}
	private void Render()
	{
		ApplyThemeSurfaces();
		canvas.SuspendLayout();
		canvas.Controls.Clear();
		Point screenOffset = GetCanvasScreenOffset();
		foreach (Entry item in entries)
		{
			// This starter label is a fixed canvas heading; keep its saved record but draw it in the form layer.
			if (IsCanvasHeading(item)) continue;
			bool canMoveEntries = FeaturePolicy.Allows(AccessShotFeature.MoveEntries);
			bool canResizeEntries = FeaturePolicy.Allows(AccessShotFeature.ResizeEntries);
			EntryTile tile = new EntryTile(item, dark, DisplayEntryTitle(item))
			{
				Location = new Point(item.X + screenOffset.X, item.Y + screenOffset.Y)
			};
			tile.MouseDown += delegate(object? _, MouseEventArgs e)
			{
				if (e.Button != MouseButtons.Left) return;
				bool ctrlSelection = (moveMode || deleteMode) && (ModifierKeys & Keys.Control) == Keys.Control;
				if (ctrlSelection)
				{
					ctrlDragPending = true; ctrlDragActive = false; selectionBoxActive = false; selectionAdditive = true;
					selectionBase.Clear(); selectionBase.UnionWith(selectedEntries); selectionInitiator = item;
					selectionBoxStart = selectionBoxCurrent = ToCanvasPoint(canvas.PointToClient(Cursor.Position)); tile.SelectionOnlyClick = true;
				}
				else if (!selectedEntries.Contains(item)) SetSelection(new[] { item });
				tile.ScreenStart = Cursor.Position; tile.StartBounds = tile.Bounds;
				tile.ResizeEdges = (canResizeEntries && !moveMode && !deleteMode && selectedEntries.Count <= 1) ? tile.GetResizeEdges(e.Location) : ResizeEdge.None;
				tile.Resizing = tile.ResizeEdges != ResizeEdge.None; tile.Dragging = false; dragStarts.Clear();
				if (moveMode && canMoveEntries && !ctrlSelection) foreach (Entry chosen in selectedEntries) dragStarts[chosen] = new Point(chosen.X, chosen.Y);
				tile.Capture = true;
			};
			tile.MouseMove += delegate(object? _, MouseEventArgs e)
			{
				if (e.Button != MouseButtons.Left) return;
				if (ctrlDragPending)
				{
					Point screen = Cursor.Position;
					if (!ctrlDragActive && Math.Abs(screen.X - tile.ScreenStart.X) + Math.Abs(screen.Y - tile.ScreenStart.Y) >= 3) { ctrlDragActive = true; selectionBoxActive = true; }
					if (ctrlDragActive)
					{
						selectionBoxCurrent = ToCanvasPoint(canvas.PointToClient(screen));
						RenderSelection();
						canvas.Invalidate();
					}
					return;
				}
				if ((!moveMode || !canMoveEntries) && (!tile.Resizing || !canResizeEntries) || tile.SelectionOnlyClick) return;
				int dx = Cursor.Position.X - tile.ScreenStart.X; int dy = Cursor.Position.Y - tile.ScreenStart.Y;
				if (!tile.Dragging && Math.Abs(dx) + Math.Abs(dy) < 3) return;
				tile.Dragging = true;
				if (moveMode && canMoveEntries)
				{
					Point screenOffset = GetCanvasScreenOffset();
					int minX = dragStarts.Values.Min(p => p.X + screenOffset.X), minY = dragStarts.Values.Min(p => p.Y + screenOffset.Y);
					dx = Math.Max(-minX, dx); dy = Math.Max(-minY, dy);
					foreach (EntryTile moving in canvas.Controls.OfType<EntryTile>()) if (dragStarts.TryGetValue(moving.Item, out Point start)) moving.Location = new Point(start.X + screenOffset.X + dx, start.Y + screenOffset.Y + dy);
				}
				else if (canResizeEntries) ResizeTile(tile, dx, dy);
			};
			tile.MouseUp += delegate(object? _, MouseEventArgs e)
			{
				if (e.Button != MouseButtons.Left) return;
				if (ctrlDragPending)
				{
					if (ctrlDragActive)
					{
						selectionBoxCurrent = ToCanvasPoint(canvas.PointToClient(Cursor.Position));
						HashSet<Entry> group = GetMarqueeSelection();
						selectionBoxActive = false;
						SetSelection(group);
					}
					else
					{
						HashSet<Entry> next = new HashSet<Entry>(selectionBase);
						if (!next.Remove(item)) next.Add(item);
						SetSelection(next);
					}
					selectionBoxActive = false; ctrlDragPending = false; ctrlDragActive = false; selectionAdditive = false; selectionInitiator = null; selectionBase.Clear();
					tile.Capture = false; tile.SelectionOnlyClick = false; dragStarts.Clear(); canvas.Invalidate(); return;
				}
				if (tile.Dragging && tile.Resizing && canResizeEntries)
				{
					Point screenOffset = GetCanvasScreenOffset();
					item.X = tile.Left - screenOffset.X; item.Y = tile.Top - screenOffset.Y;
					if (item.Orientation % 180 == 0) { item.Width = tile.Width; item.Height = tile.Height; } else { item.Width = tile.Height; item.Height = tile.Width; }
					if (!Save()) { item.X = tile.StartBounds.Left - screenOffset.X; item.Y = tile.StartBounds.Top - screenOffset.Y; item.Width = item.Orientation % 180 == 0 ? tile.StartBounds.Width : tile.StartBounds.Height; item.Height = item.Orientation % 180 == 0 ? tile.StartBounds.Height : tile.StartBounds.Width; Render(); }
				}
				else if (tile.Dragging && moveMode && canMoveEntries)
				{
					Point screenOffset = GetCanvasScreenOffset();
					foreach (EntryTile moving in canvas.Controls.OfType<EntryTile>()) if (dragStarts.ContainsKey(moving.Item)) { moving.Item.X = moving.Left - screenOffset.X; moving.Item.Y = moving.Top - screenOffset.Y; }
					if (!Save()) { foreach (var start in dragStarts) { start.Key.X = start.Value.X; start.Key.Y = start.Value.Y; } Render(); }
				}
				else if (!tile.SelectionOnlyClick && !moveMode && !deleteMode && !tile.Resizing && item.Kind != EntryKind.Label) Open(item);
				tile.Capture = false; tile.SelectionOnlyClick = false; dragStarts.Clear(); canvas.Invalidate(); UpdateOffscreenNotice();
			};
			AccessShotVisuals.TrackHover(tile);
			tile.MouseUp += (_, e) =>
			{
				if (e.Button != MouseButtons.Right) return;
				if (!selectedEntries.Contains(item)) SetSelection(new[] { item });
				ShowEntryActionMenu(item, tile, Cursor.Position);
			};
			canvas.Controls.Add(tile);
		}
		RenderSelection();
		canvas.ResumeLayout();
		canvas.Invalidate();
		UpdateOffscreenNotice();
	}

	private Size DisplaySize(Entry item) => item.Orientation % 180 == 0 ? new Size(item.Width, item.Height) : new Size(item.Height, item.Width);

	private void SetSelection(IEnumerable<Entry> items)
	{
		selectedEntries.Clear(); foreach (Entry item in items) selectedEntries.Add(item);
		selected = selectedEntries.LastOrDefault();
		if (deleteMode && selected != null) deleteButton.TrashLidOpen = true;
		RenderSelection();
	}

	private void ShowEntryActionMenu(Entry item, Control tile, Point screenPoint)
	{
		List<Entry> selection = entries.Where(selectedEntries.Contains).ToList();
		if (selection.Count == 0) selection.Add(item);
		using ContextActionWindow menu = new(F("Opciones de {0}", DisplayEntryTitle(item)), dark, neoMode, screenPoint);
		menu.AddSection(T("SELECCIÓN"), Color.FromArgb(39, 91, 158));
		AddFeatureAction(menu, F("Clonar selección ({0})", selection.Count), AccessShotFeature.CloneEntries,
			() => CloneSelection(selection));

		menu.AddSection(T("ORIENTACIÓN"), Color.FromArgb(104, 68, 151));
		AddFeatureAction(menu, T("Girar 90° a la izquierda"), AccessShotFeature.Rotation,
			() => RotateEntry(item, -90));
		AddFeatureAction(menu, T("Girar 90° a la derecha"), AccessShotFeature.Rotation,
			() => RotateEntry(item, 90));
		AddFeatureAction(menu, T("Restablecer orientación"), AccessShotFeature.Rotation,
			() => SetOrientation(item, 0));

		menu.AddSection(T("APARIENCIA"), Color.FromArgb(138, 58, 104));
		AddFeatureAction(menu, T("Color de fondo"), AccessShotFeature.BasicColorCustomization,
			() => ChangeColor(item, background: true));
		AddFeatureAction(menu, T("Color de texto"), AccessShotFeature.BasicColorCustomization,
			() => ChangeColor(item, background: false));
		AddFeatureAction(menu, T("Color al pasar el ratón…"), AccessShotFeature.AppearanceCustomization,
			() => ChangeHoverColor(item));
		CreationStyle style = StylePolicy.State(item);
		bool canCustomizeAppearance = FeaturePolicy.Allows(AccessShotFeature.AppearanceCustomization);
		AddFeatureAction(menu, T("Restablecer color al pasar el ratón"), AccessShotFeature.AppearanceCustomization,
			() => ResetHoverColor(item), enabled: !canCustomizeAppearance || style.HoverBackground.HasValue);
		AddFeatureAction(menu, T("Restaurar colores del tema"), AccessShotFeature.AppearanceCustomization,
			() => RestoreEntryTheme(item), enabled: !canCustomizeAppearance || !style.ThemeColors || style.HoverBackground.HasValue);

		menu.AddSection(T("ACCESO"), Color.FromArgb(20, 110, 98));
		menu.AddAction(T("Editar"), () => EditEntry(item.Kind, item));
		menu.AddAction(T("Eliminar"), () => DeleteEntry(item), destructive: true);

		menu.AddSection(T("CAPAS"), Color.FromArgb(143, 77, 24));
		AddFeatureAction(menu, T("MOVER ADELANTE"), AccessShotFeature.Layers,
			() => MoveEntryLayer(item, tile, 0));
		AddFeatureAction(menu, T("MOVER ATRAS"), AccessShotFeature.Layers,
			() => MoveEntryLayer(item, tile, 1));
		AddFeatureAction(menu, T("PONER EL 1º"), AccessShotFeature.Layers,
			() => MoveEntryLayer(item, tile, 2));
		AddFeatureAction(menu, T("PONER EL ÚLTIMO"), AccessShotFeature.Layers,
			() => MoveEntryLayer(item, tile, 3));

		menu.AddSection(T("TAMAÑO"), Color.FromArgb(67, 99, 44));
		AddFeatureAction(menu, T("Tamaño del texto…"), AccessShotFeature.FontSizeCustomization,
			() => ChangeFontSize(item));
		menu.AddAction(T("Tamaño del elemento…"), () => ChangeElementSize(item));

		if (ShowOwnedPopup(menu) == DialogResult.OK)
			menu.SelectedAction?.Invoke();
	}

	private void MoveEntryLayer(Entry item, Control tile, int operation) => ShowUpgradePrompt(AccessShotFeature.Layers);

	private void CloneSelection(IReadOnlyList<Entry> requested) => ShowUpgradePrompt(AccessShotFeature.CloneEntries);




	private void RenderSelection()
	{
		HashSet<Entry>? preview = selectionBoxActive ? GetMarqueeSelection() : null;
		selectionPreviewCount = preview?.Count ?? 0;
		Color? tint = ActiveSelectionTint;
		foreach (EntryTile tile in canvas.Controls.OfType<EntryTile>())
		{
			bool isSelected = preview?.Contains(tile.Item) ?? (selectedEntries.Contains(tile.Item) || tile.Item == selected);
			tile.SetSelectionStyle(isSelected, isSelected ? tint : null);
		}
	}

	private HashSet<Entry> GetMarqueeSelection()
	{
		Rectangle box = RectFromPoints(selectionBoxStart, selectionBoxCurrent);
		HashSet<Entry> result = selectionAdditive ? new(selectionBase) : new();
		if (ctrlDragActive && selectionInitiator != null) result.Add(selectionInitiator);
		result.UnionWith(entries.Where(item => !IsCanvasHeading(item)
			&& box.Contains(new Rectangle(new Point(item.X, item.Y), DisplaySize(item)))));
		return result;
	}

	private Point ToCanvasPoint(Point viewport)
	{
		Point screenOffset = GetCanvasScreenOffset();
		return new Point(viewport.X - canvas.AutoScrollPosition.X - screenOffset.X, viewport.Y - canvas.AutoScrollPosition.Y - screenOffset.Y);
	}

	private static Rectangle RectFromPoints(Point a, Point b) => Rectangle.FromLTRB(Math.Min(a.X,b.X), Math.Min(a.Y,b.Y), Math.Max(a.X,b.X), Math.Max(a.Y,b.Y));

	private void CanvasMouseDown(object? sender, MouseEventArgs e)
	{
		if (e.Button != MouseButtons.Left || (!moveMode && !deleteMode)) return;
		selectionAdditive = (ModifierKeys & Keys.Control) == Keys.Control; selectionBase.Clear(); if (selectionAdditive) selectionBase.UnionWith(selectedEntries); selectionInitiator = null;
		selectionBoxActive = true; selectionBoxStart = selectionBoxCurrent = ToCanvasPoint(e.Location); canvas.Capture = true;
		RenderSelection();
		canvas.Invalidate();
	}

	private void CanvasMouseMove(object? sender, MouseEventArgs e)
	{
		if (!selectionBoxActive || e.Button != MouseButtons.Left) return;
		selectionBoxCurrent = ToCanvasPoint(e.Location);
		RenderSelection();
		canvas.Invalidate();
	}

	private void CanvasMouseUp(object? sender, MouseEventArgs e)
	{
		if (!selectionBoxActive || e.Button != MouseButtons.Left) return;
		selectionBoxCurrent = ToCanvasPoint(e.Location);
		HashSet<Entry> group = GetMarqueeSelection();
		selectionBoxActive = false; selectionAdditive = false; selectionInitiator = null; selectionBase.Clear(); canvas.Capture = false; canvas.Invalidate();
		SetSelection(group);
	}

	private void CanvasPaint(object? sender, PaintEventArgs e)
	{
		if (neoMode) NeoTheme.DrawFrame(e.Graphics, canvas.ClientRectangle);
		else VisualDesign.DrawFrame(e.Graphics, canvas.ClientRectangle, dark);
		Point screenOffset = GetCanvasScreenOffset();
		if (!selectionBoxActive) return;
		using Font? neoFont = neoMode ? new Font(NeoTheme.FontName, Font.SizeInPoints, FontStyle.Bold) : null;
		Font captionFont = neoFont ?? Font;
		Rectangle logicalBox = RectFromPoints(selectionBoxStart, selectionBoxCurrent); Rectangle box = logicalBox; box.Offset(screenOffset); box.Offset(canvas.AutoScrollPosition);
		Color selectionOutline = neoMode ? NeoTheme.Ink : ActiveSelectionTint ?? Color.FromArgb(0, 220, 245);
		using var border = new Pen(selectionOutline, 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
		if (!neoMode)
		{
			using var fill = new SolidBrush(Color.FromArgb(55, selectionOutline));
			e.Graphics.FillRectangle(fill, box);
		}
		e.Graphics.DrawRectangle(border, box);
		string count = selectionPreviewCount == 1 ? T("1 objeto") : F("{0} objetos", selectionPreviewCount);
		Size badge = TextRenderer.MeasureText(count, captionFont);
		Rectangle badgeBounds = new Rectangle(box.Left, Math.Max(0, box.Top - badge.Height - 10), badge.Width + 14, badge.Height + 6);
		using var badgeFill = new SolidBrush(neoMode ? NeoTheme.Surface : Color.FromArgb(225, 20, 25, 34)); using var badgeBorder = new Pen(selectionOutline, 1f); using var badgeText = new SolidBrush(neoMode ? NeoTheme.Ink : Color.White);
		e.Graphics.FillRectangle(badgeFill, badgeBounds); e.Graphics.DrawRectangle(badgeBorder, badgeBounds); e.Graphics.DrawString(count, captionFont, badgeText, badgeBounds.Left + 7, badgeBounds.Top + 3);
	}

	private void RotateEntry(Entry item, int delta) => ShowUpgradePrompt(AccessShotFeature.Rotation);

	private void SetOrientation(Entry item, int orientation) => ShowUpgradePrompt(AccessShotFeature.Rotation);

	private int CountOffscreenObjects()
	{
		int visibleWidth = canvas.ClientSize.Width;
		int visibleHeight = canvas.ClientSize.Height;
		return entries.Count(item =>
		{
			if (IsCanvasHeading(item)) return false;
			Rectangle bounds = GetEntryViewportBounds(item);
			return bounds.Left < 0 || bounds.Top < 0 || bounds.Right > visibleWidth || bounds.Bottom > visibleHeight;
		});
	}

	private void PositionOffscreenNotice()
	{
		if (offscreenNotice.IsDisposed) return;
		Rectangle anchor = GetPrimaryClientAnchor();
		int left = Math.Max(anchor.Left + 8, anchor.Right - offscreenNotice.Width - 18);
		int top = Math.Max(anchor.Top + 8, anchor.Top + CanvasStart.Y + 8);
		if (selectionHelp.Visible && left < selectionHelp.Right && left + offscreenNotice.Width > selectionHelp.Left
			&& top < selectionHelp.Bottom && top + offscreenNotice.Height > selectionHelp.Top)
			top = selectionHelp.Bottom + 8;
		offscreenNotice.Location = new Point(left, top);
	}

	private void PositionModeWarning()
	{
		if (modeWarning.IsDisposed || !modeWarning.Visible) return;
		Rectangle anchor = GetPrimaryClientAnchor();
		int width = Math.Min(modeWarning.MeasureContentWidth(), Math.Max(1, anchor.Width - 32));
		int left = anchor.Left + (anchor.Width - width) / 2;
		int bottomLimit = Math.Min(anchor.Bottom, signaturePanel.IsDisposed ? anchor.Bottom : signaturePanel.Top);
		int top = Math.Max(anchor.Top + CanvasStart.Y + 8,
			bottomLimit - ModeWarningBanner.BannerHeight - 8);
		modeWarning.SetBounds(left, top, width, ModeWarningBanner.BannerHeight);
		modeWarning.BringToFront();
		int helpTop = Math.Max(anchor.Top + CanvasStart.Y + 8, canvasHeaderCaption.Bottom + 8);
		selectionHelp.PlaceAt(new Rectangle(left, helpTop,
			width, ModeWarningBanner.BannerHeight));
		if (selectionHelp.Visible) selectionHelp.BringToFront();
	}

	private void UpdateOffscreenNotice()
	{
		if (offscreenNotice.IsDisposed || canvas.ClientSize.Width <= 0 || canvas.ClientSize.Height <= 0)
		{
			return;
		}
		PositionOffscreenNotice();
		List<Entry> list = entries.Where(item =>
		{
			if (IsCanvasHeading(item)) return false;
			Rectangle bounds = GetEntryViewportBounds(item);
			return bounds.Left < 0 || bounds.Top < 0 || bounds.Right > canvas.ClientSize.Width || bounds.Bottom > canvas.ClientSize.Height;
		}).ToList();
		int count = list.Count;
		if (count == 0)
		{
			dismissedOffscreenCount = -1;
			offscreenNotice.Visible = false;
			return;
		}
		List<string> list2 = new List<string>();
		int num = list.Count((Entry item) => item.Kind == EntryKind.Application);
		int num2 = list.Count((Entry item) => item.Kind == EntryKind.Url);
		int num3 = list.Count((Entry item) => item.Kind == EntryKind.Label);
		if (num > 0)
		{
			list2.Add(F(num == 1 ? "Aplicación: {0}" : "Aplicaciones: {0}", num));
		}
		if (num2 > 0)
		{
			list2.Add(IsEnglish ? (num2 == 1 ? $"URL: {num2}" : $"URLs: {num2}") : $"URL: {num2}");
		}
		if (num3 > 0)
		{
			list2.Add(F(num3 == 1 ? "Etiqueta: {0}" : "Etiquetas: {0}", num3));
		}
		string countLabel = IsEnglish ? (count == 1 ? "1 item" : $"{count} items") : (count == 1 ? "1 objeto" : $"{count} objetos");
		offscreenText.Text = F("Hay {0} fuera de la vista inicial\n{1}", countLabel, string.Join("  ·  ", list2));
		if (dismissedOffscreenCount != count)
		{
			offscreenNotice.Visible = true;
		}
		offscreenNotice.BringToFront();
	}

	private void ResizeTile(EntryTile tile, int dx, int dy)
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.ResizeEntries)) return;
		Rectangle startBounds = tile.StartBounds;
		int val = startBounds.Left;
		int val2 = startBounds.Top;
		int num = startBounds.Width;
		int num2 = startBounds.Height;
		if ((tile.ResizeEdges & ResizeEdge.Right) != ResizeEdge.None)
		{
			num = Math.Clamp(startBounds.Width + dx, tile.Item.Orientation % 180 == 0 ? 90 : 50, tile.Item.Orientation % 180 == 0 ? 900 : 600);
		}
		if ((tile.ResizeEdges & ResizeEdge.Bottom) != ResizeEdge.None)
		{
			num2 = Math.Clamp(startBounds.Height + dy, tile.Item.Orientation % 180 == 0 ? 50 : 90, tile.Item.Orientation % 180 == 0 ? 600 : 900);
		}
		if ((tile.ResizeEdges & ResizeEdge.Left) != ResizeEdge.None)
		{
			num = Math.Clamp(startBounds.Width - dx, tile.Item.Orientation % 180 == 0 ? 90 : 50, tile.Item.Orientation % 180 == 0 ? 900 : 600);
			val = startBounds.Right - num;
		}
		if ((tile.ResizeEdges & ResizeEdge.Top) != ResizeEdge.None)
		{
			num2 = Math.Clamp(startBounds.Height - dy, tile.Item.Orientation % 180 == 0 ? 50 : 90, tile.Item.Orientation % 180 == 0 ? 600 : 900);
			val2 = startBounds.Bottom - num2;
		}
		Rectangle previous = tile.Bounds;
		tile.SetBounds(Math.Max(0, val), Math.Max(0, val2), num, num2);
		AccessShotVisuals.UpdateTileRegion(tile, tile.Item);
		canvas.Invalidate(Rectangle.Union(previous, tile.Bounds), true);
		tile.Invalidate();
	}

	private void ChangeFontSize(Entry item) => ShowUpgradePrompt(AccessShotFeature.FontSizeCustomization);

	private void ChangeElementSize(Entry item)
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.ResizeEntries)) return;
		using Form form = new Form
		{
			Text = T("Tamaño del elemento"),
			Width = 360,
			Height = 190,
			StartPosition = FormStartPosition.CenterParent,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false
		};
		NumericUpDown numericUpDown = new NumericUpDown
		{
			Left = 150,
			Top = 20,
			Width = 170,
			Minimum = 90m,
			Maximum = 900m,
			Value = Math.Clamp(item.Width, 90, 900)
		};
		NumericUpDown numericUpDown2 = new NumericUpDown
		{
			Left = 150,
			Top = 58,
			Width = 170,
			Minimum = 50m,
			Maximum = 600m,
			Value = Math.Clamp(item.Height, 50, 600)
		};
		form.Controls.Add(new Label
		{
			Text = T("Ancho (px):"),
			Left = 20,
			Top = 23,
			AutoSize = true
		});
		form.Controls.Add(numericUpDown);
		form.Controls.Add(new Label
		{
			Text = T("Alto (px):"),
			Left = 20,
			Top = 61,
			AutoSize = true
		});
		form.Controls.Add(numericUpDown2);
		Button button = new Button
		{
			Text = T("Aceptar"),
			Left = 150,
			Top = 105,
			Width = 80,
			DialogResult = DialogResult.OK
		};
		Button button2 = new Button
		{
			Text = T("Cancelar"),
			Left = 240,
			Top = 105,
			Width = 80,
			DialogResult = DialogResult.Cancel
		};
		form.Controls.Add(button);
		form.Controls.Add(button2);
		form.AcceptButton = button;
		form.CancelButton = button2;
		if (ShowAppDialog(form) == DialogResult.OK)
		{
			item.Width = (int)numericUpDown.Value;
			item.Height = (int)numericUpDown2.Value;
			Save();
			Render();
		}
	}

	private NumericDialog NumberDialog(string title, string prompt, int value, int min, int max)
	{
		return new NumericDialog(title, prompt, value, min, max, T("Aceptar"), T("Cancelar"));
	}

	private void DeleteSelected()
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.DeleteEntries)) return;
		List<Entry> targets = selectedEntries.Count > 0 ? selectedEntries.Where(entries.Contains).ToList() : (selected == null ? new List<Entry>() : new List<Entry> { selected });
		if (targets.Count == 0) { MessageBox.Show(this, T("Selecciona primero uno o varios objetos."), AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
		DeleteEntries(targets);
	}

	private void DeleteEntry(Entry item) => DeleteEntries(new[] { item });

	private void DeleteEntries(IEnumerable<Entry> candidates)
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.DeleteEntries)) return;
		List<Entry> targets = candidates.Where(entries.Contains).Distinct().ToList();
		if (targets.Count == 0) return;
		deleteButton.RunOperation(() => ConfirmAndDeleteEntries(targets));
	}

	private void ConfirmAndDeleteEntries(List<Entry> targets)
	{
		if (!ConfirmDeleteEntries(targets)) return;
		List<Entry> previousSelection = selectedEntries.ToList();
		string before = SerializeConfiguration();
		List<(Entry Item, int Index)> removed = targets.Select(item => (item, entries.IndexOf(item))).ToList();
		foreach (Entry item in targets) entries.Remove(item);
		string after = SerializeConfiguration();
		try { WriteUndoRecord(before, after); }
		catch (Exception ex)
		{
			foreach (var pair in removed.OrderBy(pair => pair.Index)) entries.Insert(Math.Min(pair.Index, entries.Count), pair.Item);
			MessageBox.Show(this, F("No se eliminó nada porque no se pudo preparar la recuperación: {0}", T(ex.Message)), AppDisplayName, MessageBoxButtons.OK, MessageBoxIcon.Error);
			return;
		}
		foreach (Entry item in targets) selectedEntries.Remove(item);
		selected = selectedEntries.LastOrDefault();
		if (!Save())
		{
			foreach (var pair in removed.OrderBy(pair => pair.Index)) entries.Insert(Math.Min(pair.Index, entries.Count), pair.Item);
			foreach (Entry item in previousSelection) selectedEntries.Add(item);
			selected = previousSelection.LastOrDefault();
			try { File.Delete(undoFile); } catch { }
			Render(); return;
		}
		deleteButton.TrashLidOpen = false;
		Render();
	}

	private bool ConfirmDeleteEntries(List<Entry> targets)
	{
		bool all = targets.Count == entries.Count;
		int apps = targets.Count(item => item.Kind == EntryKind.Application), urls = targets.Count(item => item.Kind == EntryKind.Url), labels = targets.Count(item => item.Kind == EntryKind.Label);
		using Form dialog = new Form { Text = T("Confirmar eliminación"), Width = 560, Height = all ? 430 : 390, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false };
		using Bitmap? warningImage = neoMode ? null : SystemIcons.Warning.ToBitmap();
		Control warning = neoMode
			? new Label { Text = "[!]", TextAlign = ContentAlignment.MiddleCenter }
			: new PictureBox { Image = warningImage, SizeMode = PictureBoxSizeMode.StretchImage };
		warning.SetBounds(18, 18, 36, 36);
		Label heading = new Label { Text = all ? F("Vas a vaciar el lienzo: {0} objetos", targets.Count) : F("Vas a eliminar {0} objetos del lienzo", targets.Count), Left = 66, Top = 18, Width = 460, Height = 32, Font = new Font("Segoe UI", 12f, FontStyle.Bold) };
		string appCount = apps == 1 ? T("1 aplicación") : F("{0} aplicaciones", apps);
		string urlCount = urls == 1 ? T("1 URL") : F("{0} URL", urls);
		string labelCount = labels == 1 ? T("1 etiqueta") : F("{0} etiquetas", labels);
		Label details = new Label { Text = F("{0} · {1} · {2}\r\nSe eliminan los accesos de AccesShot. Los programas y sus archivos permanecen en el PC.", appCount, urlCount, labelCount), Left = 66, Top = 56, Width = 460, Height = 45 };
		ListBox list = new ListBox { Left = 66, Top = 105, Width = 460, Height = all ? 190 : 175 };
		foreach (Entry item in targets) list.Items.Add($"{KindName(item.Kind)} — {DisplayEntryTitle(item)}");
		CheckBox confirmAll = new CheckBox { Text = T("Confirmo que quiero vaciar todo el lienzo"), Left = 66, Top = 305, Width = 400, Visible = all };
		Button cancel = new Button { Text = T("Cancelar"), Left = 270, Top = all ? 350 : 320, Width = 95, Height = 30, DialogResult = DialogResult.Cancel };
		Button delete = new Button { Text = F("Eliminar estos {0} objetos", targets.Count), Left = 372, Top = cancel.Top, Width = 160, Height = 30, DialogResult = DialogResult.Yes, Enabled = !all };
		confirmAll.CheckedChanged += delegate { delete.Enabled = confirmAll.Checked; };
		dialog.Controls.AddRange(new Control[] { warning, heading, details, list, confirmAll, cancel, delete }); dialog.CancelButton = cancel; dialog.Shown += delegate { cancel.Focus(); };
		return ShowAppDialog(dialog) == DialogResult.Yes;
	}

	private string KindName(EntryKind kind) => kind switch { EntryKind.Application => T("Aplicación"), EntryKind.Url => "URL", _ => T("Etiqueta") };

	private void ChangeColor(Entry item, bool background)
	{
		if (!RequireFeature(AccessShotFeature.BasicColorCustomization)) return;
		TileColors current = StylePolicy.Colors(item, dark, hover: false, selected: false);
		Color initialColor = background ? current.Background : current.Text;
		using ColorPaletteDialog picker = CreateColorPaletteDialog(initialColor, T(background ? "Color de fondo" : "Color de texto"), item.Kind);
		if (ShowAppDialog(picker, neoMode ? NeoTheme.GetEntryAccent(item.Kind) : null) != DialogResult.OK) return;
		StylePolicy.PrepareCustom(this, item);
		if (background) item.Background = picker.SelectedColor.ToArgb();
		else item.Foreground = picker.SelectedColor.ToArgb();
		StylePolicy.MarkCustom(this, item);
		Save();
		Render();
	}

	private void ChangeHoverColor(Entry item) => ShowUpgradePrompt(AccessShotFeature.AppearanceCustomization);

	private ColorPaletteDialog CreateColorPaletteDialog(Color initialColor, string title, EntryKind kind)
	{
		Color accent = neoMode ? NeoTheme.GetEntryAccent(kind) : dark ? VisualDesign.SignatureBlue : Color.FromArgb(0, 113, 168);
		return new ColorPaletteDialog(initialColor, dark, neoMode, accent, title,
			T("Paleta de colores"), T("Color HEX:"), T("Aplicar"), T("Cancelar"),
			FeaturePolicy.IsFreemium ? ColorPaletteDialog.ReducedPalette : null,
			allowCustomHex: !FeaturePolicy.IsFreemium);
	}

	private void ResetHoverColor(Entry item) => ShowUpgradePrompt(AccessShotFeature.AppearanceCustomization);

	private void RestoreEntryTheme(Entry item) => ShowUpgradePrompt(AccessShotFeature.AppearanceCustomization);

	private void Open(Entry item)
	{
		if (!FeaturePolicy.Allows(AccessShotFeature.OpenEntries)) return;
		bool hasBrowserId = !string.IsNullOrWhiteSpace(item.BrowserId);
		bool hasProfileDirectory = !string.IsNullOrWhiteSpace(item.BrowserProfileDirectory);
		if (FeaturePolicy.Allows(AccessShotFeature.BrowserProfileManagement)
			&& item.Kind == EntryKind.Url && hasBrowserId != hasProfileDirectory)
		{
			MessageBox.Show(T("El perfil guardado está incompleto. Edita el acceso y selecciona de nuevo un perfil."));
			return;
		}
		bool useBrowserProfile = FeaturePolicy.Allows(AccessShotFeature.BrowserProfileManagement)
			&& !string.IsNullOrWhiteSpace(item.BrowserId) && !string.IsNullOrWhiteSpace(item.BrowserProfileDirectory);
		if (item.Kind == EntryKind.Url)
		{
			bool hasUrl = !string.IsNullOrWhiteSpace(item.Target);
			if (!hasUrl && !useBrowserProfile)
			{
				MessageBox.Show(T("La URL guardada no es válida."));
				return;
			}
			if (hasUrl && !IsValidHttpUrl(item.Target))
			{
				MessageBox.Show(T("La URL guardada no es válida."));
				return;
			}
			string prompt = useBrowserProfile
				? hasUrl
					? F("AccesShot abrirá esta dirección en {0} y podría conectarse a Internet:\n\n{1}\n\n¿Permitirlo?", BrowserProfiles.GetBrowserName(item.BrowserId!), new Uri(item.Target).AbsoluteUri)
					: F("AccesShot abrirá una pestaña nueva en el perfil {0}. El navegador podría conectarse a Internet. ¿Permitirlo?", item.BrowserProfileDirectory!)
				: F("AccesShot abrirá esta dirección en el navegador y podría conectarse a Internet:\n\n{0}\n\n¿Permitirlo?", new Uri(item.Target).AbsoluteUri);
			DialogResult dialogResult = MessageBox.Show(prompt, T("Permiso para abrir Internet"), MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
			if (dialogResult != DialogResult.Yes)
			{
				return;
			}
		}
		else if (!AppTargets.Exists(item.Target))
		{
			MessageBox.Show(T("La aplicación o el archivo de destino ya no está disponible."), AppDisplayName);
			return;
		}
		try
		{
			if (item.Kind == EntryKind.Url && useBrowserProfile)
			{
				BrowserProfiles.Open(item.BrowserId!, item.BrowserProfileDirectory!, item.Target);
				return;
			}
			ProcessStartInfo processStartInfo = AppTargets.CreateStartInfo(item.Target);
			processStartInfo.UseShellExecute = true;
			Process.Start(processStartInfo);
		}
		catch (Exception ex)
		{
			MessageBox.Show(F("No se pudo abrir el acceso: {0}", T(ex.Message)), AppDisplayName);
		}
	}

	private static bool IsValidHttpUrl(string value)
		=> Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
			&& (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
			&& !string.IsNullOrWhiteSpace(uri.Host);
}
