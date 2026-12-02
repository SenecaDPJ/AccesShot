using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class ActionTile : Control
{
	public const int LayoutVerticalMargin = 2;
	public const int NeoBodyTopInset = 7;
	public const int NeoBodyBottomInset = 27;
	public const int NeoBodyHeight = 152 - NeoBodyTopInset - NeoBodyBottomInset;

	private static readonly Color ShootBlue = Color.FromArgb(46, 132, 220);
	private string title;
	private readonly Color activeAccent;
	private readonly Bitmap? silverOpen, silverClosed;
	private readonly Bitmap? idleImage;
	private readonly Bitmap? activeImage;
	private readonly SwitchSlide? modeSlide;
	private readonly Bitmap? modeTrackOff;
	private readonly Bitmap? modeTrackOn;
	private readonly Color modeColor;
	private readonly bool creationIcon;
	private readonly ThemeSwitchVisual? themeSwitch;
	private readonly ToolTip? reloadHelp;
	private readonly Bitmap? reloadTrack;
	private bool draggingReload;
	private int reloadStartY;
	private double reloadPosition;
	private System.Windows.Forms.Timer? feedbackTimer;
	private bool hovered;
	private bool pressed;
	private Keys activationKey;
	private System.Windows.Forms.Timer? flowTimer;
	private long flowStart;

	private void SetFlow(bool running)
	{
		if (!AnimationPolicy.ContinuousEffects)
		{
			flowTimer?.Stop();
			return;
		}
		if (running)
		{
			if (flowTimer == null)
			{
				flowTimer = new System.Windows.Forms.Timer { Interval = AnimationPolicy.FrameInterval(32) };
				flowTimer.Tick += (_, _) => Invalidate();
			}
			flowStart = Environment.TickCount64;
			flowTimer.Start();
		}
		else flowTimer?.Stop();
	}

	private bool operationActive;
	private System.Windows.Forms.Timer? creationTimer;
	private long creationStarted;
	private bool lowCostPulseActive;

	private double CreationPulse
	{
		get
		{
			int period = AnimationPolicy.PulsePeriodMs;
			return (1 - Math.Cos((Environment.TickCount64 - creationStarted) * (2 * Math.PI / period))) / 2;
		}
	}
	private bool active;
	private bool trashLidOpen;
	private bool dark = true;
	private bool neo;
	private bool isEnglish;
	private bool transparentSurface;
	private bool upgradeLocked;
	private int shootModeState;

	public string SpanishTitle { get; }
	public Color Accent { get; }
	public int ShootModeState => shootModeState;

	public bool IsEnglish
	{
		get => isEnglish;
		set { isEnglish = value; UpdateAccessibleState(); Invalidate(); }
	}

	public string Title
	{
		get => title;
		set
		{
			title = value;
			AccessibleName = value;
			UpdateAccessibleState();
			Invalidate();
		}
	}

	public bool Active
	{
		get => active;
		set
		{
			if (active == value) return;
			active = value;
			modeSlide?.SetPosition(value ? 1 : 0, animate: true);
			if (modeSlide != null) SetFlow(value);
			UpdateAccessibleState();
			Invalidate();
		}
	}

	public bool UpgradeLocked
	{
		get => upgradeLocked;
		set { if (upgradeLocked == value) return; upgradeLocked = value; Invalidate(); }
	}

	public bool TrashLidOpen
	{
		set
		{
			if (trashLidOpen == value) return;
			trashLidOpen = value;
			SetFlow(value);
			Invalidate();
		}
	}

	public void RunOperation(Action action, bool linger = false)
	{
		feedbackTimer?.Stop();
		creationTimer?.Stop();
		lowCostPulseActive = false;
		pressed = false;
		operationActive = true;
		bool lowCostSelectionPulse = linger && creationIcon && AnimationPolicy.LowCost;
		bool completed = false;
		try
		{
			if (lowCostSelectionPulse) StartLowCostSelectionPulse();
			Refresh();
			action();
			completed = true;
		}
		finally
		{
			if (!IsDisposed && linger && completed && AnimationPolicy.Enabled && !lowCostSelectionPulse)
			{
				operationActive = true;
				if (creationIcon)
				{
					creationStarted = Environment.TickCount64;
					if (creationTimer == null)
					{
						creationTimer = new System.Windows.Forms.Timer { Interval = AnimationPolicy.FrameInterval(32) };
						creationTimer.Tick += (_, _) => Invalidate();
					}
					creationTimer.Interval = AnimationPolicy.FrameInterval(32);
					creationTimer.Start();
				}
				if (feedbackTimer == null)
				{
					feedbackTimer = new System.Windows.Forms.Timer { Interval = AnimationPolicy.TransitionDuration(280) };
					feedbackTimer.Tick += (_, _) =>
					{
						feedbackTimer.Stop();
						EndOperation();
					};
				}
				feedbackTimer.Interval = AnimationPolicy.TransitionDuration(280);
				feedbackTimer.Start();
				Invalidate();
			}
			else
			{
				EndOperation();
			}
		}
	}

	private void EndOperation()
	{
		if (!IsDisposed) creationTimer?.Stop();
		operationActive = false;
		lowCostPulseActive = false;
		if (!IsDisposed) Invalidate();
	}

	private void StartLowCostSelectionPulse()
	{
		if (!AnimationPolicy.LowCost || IsDisposed) return;
		creationStarted = Environment.TickCount64;
		lowCostPulseActive = true;
		if (creationTimer == null)
		{
			creationTimer = new System.Windows.Forms.Timer { Interval = AnimationPolicy.PulseFrameInterval(160) };
			creationTimer.Tick += (_, _) => Invalidate();
		}
		creationTimer.Interval = AnimationPolicy.PulseFrameInterval(160);
		creationTimer.Stop();
		creationTimer.Start();
		Invalidate();
	}

	public ActionTile(string text, string? illustration, Color accent, Color activeColor)
	{
		SpanishTitle = text;
		title = text;
		if (illustration == "theme")
		{
			themeSwitch = new ThemeSwitchVisual(Invalidate);
		}
		else if (illustration is "move" or "deleteModeFocus")
		{
			modeSlide = new SwitchSlide(Invalidate, 0, binary: true);
			modeTrackOff = LoadIllustration("theme-track-light");
			modeColor = illustration == "move" ? Color.FromArgb(18, 179, 83) : Color.FromArgb(218, 47, 58);
			modeTrackOn = TintModeTrack(modeTrackOff, modeColor);
			if (illustration == "move")
			{
				idleImage = LoadIllustration("move-idle");
				activeImage = LoadIllustration("move-active");
			}
		}
		else if (illustration == "reload")
		{
			reloadHelp = new ToolTip { OwnerDraw = true };
			reloadHelp.Popup += (_, e) => e.ToolTipSize = ReloadHelpSize();
			reloadHelp.Draw += (_, e) =>
			{
				e.DrawBackground();
				e.DrawBorder();
				TextRenderer.DrawText(e.Graphics, e.ToolTipText, Font, e.Bounds, SystemColors.InfoText,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			};
			reloadTrack = LoadIllustration("theme-track-light");
		}
		else if (illustration is "application" or "url" or "label") creationIcon = true;
		else if (illustration != null)
		{
			idleImage = LoadIllustration(illustration + "-idle");
			activeImage = LoadIllustration(illustration + "-active");
			if (illustration == "delete")
			{
				silverOpen = SilverFinish(idleImage);
				silverClosed = SilverFinish(activeImage);
			}
		}
		Accent = accent;
		activeAccent = activeColor;
		Size = new Size(112, 152);
		Margin = new Padding(3, LayoutVerticalMargin, 3, LayoutVerticalMargin);
		Cursor = Cursors.Hand;
		BackColor = VisualDesign.ToolbarFill(dark);
		AccessibleName = text;
		AccessibleRole = AccessibleRole.PushButton;
		UpdateAccessibleState();
		TabStop = true;
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
	}

	private static Bitmap SilverFinish(Bitmap original)
	{
		Bitmap silver = new(original.Width, original.Height);
		for (int y = 0; y < original.Height; y++)
		for (int x = 0; x < original.Width; x++)
		{
			Color p = original.GetPixel(x, y);
			// The red channel carries the enamel's original lighting, including its specular highlights.
			int v = (int)(p.R * .82 + p.G * .18);
			silver.SetPixel(x, y, Color.FromArgb(p.A, v * 96 / 100, v * 98 / 100, v));
		}
		return silver;
	}

	internal static Bitmap LoadIllustration(string name)
	{
		string resource = $"AccessShot.ActionArt.{name}.png";
		using Stream stream = typeof(ActionTile).Assembly.GetManifestResourceStream(resource)
			?? throw new InvalidOperationException($"Missing action illustration: {resource}");
		using Bitmap source = new(stream);
		return new Bitmap(source);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			flowTimer?.Dispose();
			creationTimer?.Dispose();
			feedbackTimer?.Dispose();
			silverOpen?.Dispose(); silverClosed?.Dispose();
			idleImage?.Dispose();
			activeImage?.Dispose();
			reloadHelp?.Dispose(); reloadTrack?.Dispose();
			modeSlide?.Dispose();
			modeTrackOff?.Dispose();
			modeTrackOn?.Dispose();
			themeSwitch?.Dispose();
		}
		base.Dispose(disposing);
	}

	public void SetTheme(bool useDarkTheme, bool useNeoTheme, bool useTransparentSurface = false)
	{
		dark = useDarkTheme;
		neo = useNeoTheme;
		transparentSurface = useTransparentSurface;
		BackColor = transparentSurface ? VisualDesign.DesktopKey : neo ? NeoTheme.Surface : VisualDesign.ToolbarFill(dark);
		Invalidate();
	}


	public void SetThemeSelection(bool light, bool animate)
	{
		Active = light;
		themeSwitch?.SetLight(light, animate);
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		e.Graphics.Clear(BackColor);
	}

	protected override void OnMouseEnter(EventArgs e)
	{
		base.OnMouseEnter(e);
		hovered = true;
		Invalidate();
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		hovered = false;
		pressed = false;
		Invalidate();
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button != MouseButtons.Left) return;
		if (reloadHelp != null)
		{
			reloadHelp.Hide(this);
			Rectangle track = ThemeSwitchVisual.GetTrackBounds(GetIconBounds());
			draggingReload = ThemeSwitchVisual.GetKnobBounds(track, 0).Contains(e.Location);
			reloadStartY = e.Y;
			Capture = true;
		}
		pressed = true;
		Focus();
		Invalidate();
	}

	protected override void OnClick(EventArgs e)
	{
		if (reloadHelp == null) base.OnClick(e);
		else if (activationKey != Keys.None || Control.MouseButtons == MouseButtons.None && !Capture) ShowReloadHelp();
	}

	private string ReloadHelpText => isEnglish ? "Press and slide" : "pulsa y desliza";

	private Size ReloadHelpSize() => TextRenderer.MeasureText(ReloadHelpText, Font) + new Size(8, 4);

	private void ShowReloadHelp() => reloadHelp?.Show(ReloadHelpText, this, (Width - ReloadHelpSize().Width) / 2, Height, 1800);

	private void UpdateReloadPosition(int y)
	{
		Rectangle track = ThemeSwitchVisual.GetTrackBounds(GetIconBounds());
		int travel = track.Height - track.Width;
		reloadPosition = Math.Clamp((y - reloadStartY) / (double)Math.Max(1, travel), 0, 1);
		Invalidate();
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (draggingReload) UpdateReloadPosition(e.Y);
	}

	protected override void OnMouseCaptureChanged(EventArgs e)
	{
		base.OnMouseCaptureChanged(e);
		if (!Capture && draggingReload) { draggingReload = false; reloadPosition = 0; Invalidate(); }
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		if (reloadHelp != null && e.Button == MouseButtons.Left)
		{
			if (draggingReload) UpdateReloadPosition(e.Y);
			Rectangle track = ThemeSwitchVisual.GetTrackBounds(GetIconBounds());
			bool complete = draggingReload && reloadPosition >= .96 && e.X >= track.Left && e.X < track.Right && e.Y <= track.Bottom;
			draggingReload = false;
			pressed = false;
			Capture = false;
			base.OnMouseUp(e);
			if (complete) { Refresh(); base.OnClick(EventArgs.Empty); }
			else ShowReloadHelp();
			reloadPosition = 0;
			Invalidate();
			return;
		}
		base.OnMouseUp(e);
		pressed = false;
		Invalidate();
	}

	private Rectangle GetIconBounds()
	{
		if (neo)
			return new Rectangle(3, NeoBodyTopInset + 5, Width - 6, Height - NeoBodyTopInset - NeoBodyBottomInset - 36);
		int size = Math.Min(Width - 8, Height - 48);
		return new Rectangle((Width - size) / 2, 1, size, size);
	}

	protected override bool IsInputKey(Keys keyData)
	{
		return keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if (e.Modifiers != Keys.None || e.KeyCode is not (Keys.Enter or Keys.Space)) return;
		activationKey = e.KeyCode;
		e.Handled = true;
		Invalidate();
	}

	protected override void OnKeyUp(KeyEventArgs e)
	{
		base.OnKeyUp(e);
		if (activationKey == Keys.None || e.KeyCode != activationKey) return;
		activationKey = Keys.None;
		e.Handled = true;
		Invalidate();
		if (e.Modifiers == Keys.None)
		{
			OnClick(EventArgs.Empty);
		}
	}

	protected override void OnLostFocus(EventArgs e)
	{
		base.OnLostFocus(e);
		activationKey = Keys.None;
		Invalidate();
	}

	protected override void OnGotFocus(EventArgs e)
	{
		base.OnGotFocus(e);
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

		bool statusActive = active || operationActive;
		bool showFooter = statusActive || pressed || activationKey != Keys.None;
		if (neo)
		{
			PaintNeo(graphics, statusActive, showFooter);
			DrawUpgradeVeil(graphics);
			return;
		}

		Rectangle imageBounds = GetIconBounds();
		if (transparentSurface)
		{
			RectangleF surfaceBounds = new(2f, 2f, Width - 4f, Height - 28f);
			using GraphicsPath surfaceShape = VisualDesign.RoundedRectangle(surfaceBounds, 12f);
			using SolidBrush surfaceFill = new(VisualDesign.ShootSurface(dark, neo: false));
			using Pen surfaceBorder = new(VisualDesign.ShootBorder(dark, neo: false), 1f);
			graphics.FillPath(surfaceFill, surfaceShape);
			graphics.DrawPath(surfaceBorder, surfaceShape);
		}
		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
		// The existing trash artwork has an open idle frame and a closed active frame.
		bool useActiveImage = SpanishTitle == "ELIMINAR" ? !trashLidOpen : statusActive;
		Bitmap? image = useActiveImage ? activeImage : idleImage;
		if (!dark && silverClosed != null) image = trashLidOpen ? silverOpen : silverClosed;
		if (modeSlide != null) DrawModeSwitch(graphics, imageBounds);
		else if (reloadTrack != null) DrawReload(graphics, imageBounds);
		else if (themeSwitch != null) themeSwitch.Draw(graphics, imageBounds, neo: false, VisualDesign.ThemeText(dark));
		else if (creationIcon)
		{
			CreationIcon.Draw(graphics, imageBounds, SpanishTitle, statusActive || pressed || hovered,
				operationActive && AnimationPolicy.Enabled ? Environment.TickCount64 - creationStarted : null,
				lowCostPulseActive && AnimationPolicy.LowCost ? (float)(CreationPulse * .62) : 0,
				dark ? Color.Yellow : VisualDesign.SignatureBlue);
		}
		else if (image != null)
		{
			graphics.DrawImage(image, imageBounds);
			if (trashLidOpen && AnimationPolicy.ContinuousEffects) DrawFallingPaper(graphics, imageBounds, Environment.TickCount64 - flowStart);
		}
		else
		{
			bool neoModeButton = SpanishTitle == "MODO NEO";
			bool showNeoPreview = neoModeButton && (active ^ hovered);
			Color terminalInk = NeoTheme.Ink;
			if (neoModeButton)
			{
				terminalInk = showNeoPreview ? NeoTheme.HoverInk
					: dark ? Color.FromArgb(163, 255, 48) : Color.FromArgb(40, 94, 32);
			}
			NeoTheme.DrawTerminal(graphics, imageBounds, terminalInk, neoModeButton ? showNeoPreview : statusActive);
		}

		RectangleF titleBounds = new(3f, imageBounds.Bottom + 1f, Width - 6f, Height - imageBounds.Bottom - 26f);
		using Font titleFont = FitTitleFont(graphics, title, titleBounds.Width);
		Color titleColor = VisualDesign.ThemeText(dark);
		using SolidBrush titleBrush = new(hovered && dark ? Color.White : titleColor);
		using StringFormat titleFormat = new()
		{
			Alignment = StringAlignment.Center,
			LineAlignment = StringAlignment.Center,
			FormatFlags = StringFormatFlags.NoWrap,
			Trimming = StringTrimming.EllipsisCharacter
		};
		graphics.DrawString(title, titleFont, titleBrush, titleBounds, titleFormat);
		if (hovered)
		{
			using Pen underline = new(titleColor, 1f);
			float textWidth = Math.Min(titleBounds.Width, graphics.MeasureString(title, titleFont).Width);
			float center = Width / 2f;
			graphics.DrawLine(underline, center - textWidth / 2f, titleBounds.Bottom - 3, center + textWidth / 2f, titleBounds.Bottom - 3);
		}

		if (themeSwitch != null)
		{
			PaintThemeFooter(graphics);
		}
		else if (showFooter)
		{
			string footerText = statusActive ? (isEnglish ? "ACTIVE" : "ACTIVO") : (isEnglish ? "IN USE" : "EN USO");
			RectangleF footerBounds = new(8f, Height - 23f, Width - 16f, 20f);
			using GraphicsPath footerFlap = VisualDesign.RoundedRectangle(footerBounds, 5f);
			Color footerColor = statusActive ? activeAccent : Accent;
			using SolidBrush footerFill = new(footerColor);
			using Pen footerOutline = new(Color.FromArgb(170, 28, 33, 39), 1f);
			graphics.FillPath(footerFill, footerFlap);
			graphics.DrawPath(footerOutline, footerFlap);
			using Font footerFont = new("Segoe UI", 7.5f, FontStyle.Bold, GraphicsUnit.Point);
			Color footerTextColor = footerColor.GetBrightness() < .45f ? Color.White : Color.FromArgb(28, 33, 39);
			TextRenderer.DrawText(graphics, footerText, footerFont, Rectangle.Round(footerBounds), footerTextColor,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
		}

		if (Focused && ShowFocusCues)
		{
			RectangleF focusBounds = new(2f, 2f, Width - 5f, titleBounds.Bottom - 3f);
			using GraphicsPath focusShape = VisualDesign.RoundedRectangle(focusBounds, 8f);
			using Pen focusPen = new(titleColor, 1.1f) { DashStyle = DashStyle.Dot };
			graphics.DrawPath(focusPen, focusShape);
		}
		DrawUpgradeVeil(graphics);
	}

	private void DrawUpgradeVeil(Graphics graphics)
	{
		if (!UpgradeLocked) return;
		using SolidBrush veil = new(Color.FromArgb(112, 78, 85, 93));
		graphics.FillRectangle(veil, ClientRectangle);
	}

	private void PaintNeo(Graphics graphics, bool statusActive, bool showFooter)
	{
		Rectangle body = new(3, NeoBodyTopInset, Width - 6, Height - NeoBodyTopInset - NeoBodyBottomInset);
		Color ink = hovered ? GetNeoHoverColor(SpanishTitle) : NeoTheme.Ink;
		if (transparentSurface)
		{
			Rectangle surfaceBounds = Rectangle.Inflate(body, -1, -1);
			using GraphicsPath surfaceShape = VisualDesign.RoundedRectangle(surfaceBounds, 10f);
			using SolidBrush surfaceFill = new(NeoTheme.Surface);
			graphics.FillPath(surfaceFill, surfaceShape);
		}
		NeoTheme.DrawFrame(graphics, body, ink);
		if (hovered || (Focused && ShowFocusCues))
			NeoTheme.DrawFrame(graphics, Rectangle.Inflate(body, -3, -3), ink);

		Rectangle icon = GetIconBounds();
		if (modeSlide != null) DrawModeSwitch(graphics, icon);
		else if (reloadTrack != null) DrawReload(graphics, icon);
		else if (themeSwitch != null)
		{
			themeSwitch.Draw(graphics, icon, neo: true, ink);
		}
		else if (idleImage == null && !creationIcon)
		{
			bool neoModeButton = SpanishTitle == "MODO NEO";
			bool showNeoPreview = neoModeButton && active && !hovered;
			Color iconInk = ink;
			if (neoModeButton)
			{
				iconInk = showNeoPreview ? NeoTheme.HoverInk
					: dark ? Color.FromArgb(163, 255, 48) : Color.FromArgb(40, 94, 32);
			}
			NeoTheme.DrawTerminal(graphics, icon, iconInk, neoModeButton ? showNeoPreview : statusActive);
		}
		else
		{
			if (creationIcon && operationActive && AnimationPolicy.ContinuousEffects)
			{
				var state = graphics.Save();
				float scale = Math.Min(icon.Width, icon.Height) / 104f;
				graphics.TranslateTransform(icon.Left + icon.Width / 2f, icon.Top + icon.Height / 2f);
				graphics.ScaleTransform(scale, scale);
				CreationIcon.DrawOrbit(graphics, GetNeoHoverColor(SpanishTitle), Environment.TickCount64 - creationStarted);
				graphics.Restore(state);
			}
		Color iconInk = creationIcon && operationActive &&
			(AnimationPolicy.ContinuousEffects || lowCostPulseActive && AnimationPolicy.LowCost)
			? MixColor(NeoTheme.Ink, GetNeoHoverColor(SpanishTitle), CreationPulse) : ink;
			NeoTheme.DrawActionIcon(graphics, icon, SpanishTitle, trashLidOpen, iconInk);
			if (trashLidOpen && AnimationPolicy.ContinuousEffects) DrawFallingPaper(graphics, icon, Environment.TickCount64 - flowStart, neoStyle: true);
		}
		Rectangle caption = new(body.Left + 4, body.Bottom - 33, body.Width - 8, 26);
		NeoTheme.DrawText(graphics, title, caption, Width < 100 ? 8 : 8.5f, FontStyle.Bold, ink: ink);
		if (themeSwitch != null || showFooter)
		{
			Rectangle footer = new(3, Height - 25, Width - 6, 24);
			NeoTheme.DrawFrame(graphics, footer, ink);
			string label = themeSwitch != null ? ThemeName : statusActive ? (isEnglish ? "ACTIVE" : "ACTIVO") : (isEnglish ? "IN USE" : "EN USO");
			NeoTheme.DrawText(graphics, label, footer, 8, FontStyle.Bold, ink: ink);
		}
	}

	private static Color MixColor(Color a, Color b, double amount) => Color.FromArgb(
		(int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));

	private static Bitmap TintModeTrack(Bitmap track, Color color)
	{
		// Retain the bevel, highlights and transparent edge from the idle artwork.
		Bitmap tinted = new(track.Width, track.Height);
		for (int y = 0; y < track.Height; y++)
		for (int x = 0; x < track.Width; x++)
		{
			Color pixel = track.GetPixel(x, y);
			double light = (.2126 * pixel.R + .7152 * pixel.G + .0722 * pixel.B) / 255;
			Color shade = light <= .9 ? MixColor(Color.Black, color, light / .9)
				: MixColor(color, Color.White, (light - .9) * 9);
			tinted.SetPixel(x, y, Color.FromArgb(pixel.A, shade));
		}
		return tinted;
	}

	private static void DrawScanner(Graphics g, Rectangle track, Color color, long ms, float strength, bool neoStyle)
	{
		float width = track.Width * .74f;
		float pitch = width / 7;
		float height = pitch * 1.32f;
		float left = track.Left + (track.Width - width) / 2;
		float top = track.Top + track.Height * .30f;
		using var housing = VisualDesign.RoundedRectangle(new RectangleF(left - 2, top - 2, width + 4, height + 4), 3);
		using SolidBrush baseFill = new(Color.FromArgb((int)(225 * strength), 17, 24, 28));
		g.FillPath(baseFill, housing);
		double phase = ms * Math.PI / 750;
		double head = 3 - 3 * Math.Cos(phase);
		for (int i = 0; i < 7; i++)
		{
			double intensity = 0;
			for (int j = 0; j < 6; j++)
			{
				double distance = i - (3 - 3 * Math.Cos(phase - j * .14));
				intensity = Math.Max(intensity, Math.Exp(-distance * distance * 1.7 - j * .33));
			}
			if (neoStyle)
			{
				Color phosphor = MixColor(Color.Black, color, .16 + .84 * intensity);
				using SolidBrush segment = new(Color.FromArgb((int)(255 * strength), phosphor));
				g.FillRectangle(segment, left + i * pitch + .5f, top, pitch - 1, height);
				continue;
			}
			Color lens = MixColor(ControlPaint.DarkDark(color), ControlPaint.Light(color), intensity);
			using SolidBrush glow = new(Color.FromArgb((int)(62 * intensity * strength), color));
			float x = left + i * pitch;
			g.FillEllipse(glow, x - 2, top - 3, pitch + 4, height + 6);
			using SolidBrush lamp = new(Color.FromArgb((int)(255 * strength), lens));
			using var cell = VisualDesign.RoundedRectangle(new RectangleF(x + .5f, top, pitch - 1, height), 1);
			g.FillPath(lamp, cell);
			using SolidBrush core = new(Color.FromArgb((int)(225 * strength * Math.Exp(-2 * (i-head)*(i-head))), Color.White));
			g.FillEllipse(core, x + pitch * .29f, top + height * .22f, pitch * .42f, height * .55f);
		}
	}

	private static readonly PointF[] PaperEdges = { new(-.95f,-.2f), new(-.6f,-.83f), new(.05f,-1),
		new(.73f,-.62f), new(1,.14f), new(.48f,.88f), new(-.33f,.95f), new(-.87f,.53f) };

	private static void DrawFallingPaper(Graphics g, Rectangle bounds, long ms, bool neoStyle = false)
	{
		float t = (ms % 1550) / 1170f;
		if (t >= 1) return;
		float w = bounds.Width, h = bounds.Height;
		float x = bounds.Left + w * (.5f + .38f * (1-t) * (1-t));
		float y = bounds.Top + h * (.09f - .07f*t + .48f*t*t);
		float radius = w * (.018f + .079f*t);
		var state = g.Save();
		try
		{
			// The front lip of the illustrated bin is at 42% of the artwork height.
			float lip = neoStyle ? h / 2 - 13 * .32f * Math.Min(1f, Math.Min(w, h) / 56f) : h * .42f;
			g.SetClip(new RectangleF(bounds.Left, bounds.Top, w, lip), CombineMode.Intersect);
			g.TranslateTransform(x,y);
			g.RotateTransform(-65 + 185*t);
			g.ScaleTransform(radius,radius);
			using LinearGradientBrush paper = new(new RectangleF(-1,-1,2,2), Color.White, Color.SlateGray, 60f);
			g.FillPolygon(neoStyle ? Brushes.Black : paper,PaperEdges);
			using SolidBrush fold = new(Color.FromArgb(185,196,205));
			if (!neoStyle) g.FillPolygon(fold,new PointF[] { PaperEdges[1],new(.06f,.02f),PaperEdges[7] });
			using Pen crease = new(neoStyle ? NeoTheme.Ink : Color.FromArgb(128,69,82,91), neoStyle ? Math.Max(.12f, 1f/radius) : .09f) { LineJoin = LineJoin.Round };
			g.DrawPolygon(crease,PaperEdges);
			g.DrawLines(crease,new PointF[] { PaperEdges[1],new(.06f,.02f),PaperEdges[3] });
			g.DrawLine(crease,new PointF(.06f,.02f),PaperEdges[5]);
		}
		finally { g.Restore(state); }
	}

	private void DrawModeSwitch(Graphics g, Rectangle bounds)
	{
		if (bounds.Width < 24 || bounds.Height < 24) return;
		Rectangle track = ThemeSwitchVisual.GetTrackBounds(bounds);
		float position = (float)modeSlide!.Position;
		Rectangle knob = ThemeSwitchVisual.GetKnobBounds(track, position);
		Color ink = neo ? NeoTheme.Ink : Color.FromArgb(58, 79, 99);
		bool neoMove = neo && SpanishTitle == "MODO MOVER";
		Color target = neoMove ? Color.Yellow : modeColor;
		Color knobColor = neoMove ? MixColor(Color.Black, target, position) : Color.Black;
		using Pen rim = new(neoMove ? MixColor(ink, target, position) : ink, ThemeSwitchVisual.NeoStrokeWidth);
		if (neo)
		{
			using GraphicsPath path = VisualDesign.RoundedRectangle(track, track.Width / 2f);
			using SolidBrush fill = new(Color.FromArgb((int)(255 * position), ControlPaint.Dark(target)));
			using Pen outline = new(MixColor(ink, target, position), ThemeSwitchVisual.NeoStrokeWidth);
			g.FillPath(fill, path);
			g.DrawPath(outline, path);
		}
		else
		{
			g.InterpolationMode = InterpolationMode.HighQualityBicubic;
			ThemeSwitchVisual.DrawBlend(g, modeTrackOff!, modeTrackOn!, track, position);
			if (position < 1)
				ThemeSwitchVisual.FillWell(g, track, Color.FromArgb((int)Math.Round(255 * (1 - position)), dark ? Color.Black : Color.White));

		}
		if (position > 0 && AnimationPolicy.ContinuousEffects) DrawScanner(g, track, target, Environment.TickCount64 - flowStart, position, neo);
		using LinearGradientBrush face = new(knob, neo ? knobColor : Color.White,
			neo ? knobColor : Color.FromArgb(167, 194, 213), 65f);
		g.FillEllipse(face, knob);
		g.DrawEllipse(rim, knob);
		float radius = knob.Width * .35f;
		float cx = knob.Left + knob.Width / 2f;
		float cy = knob.Top + knob.Height / 2f;
		if (neoMove)
		{
			using Pen arrow = new(position < .5f ? ink : Color.Black, Math.Max(1.4f, knob.Width * .055f))
				{ LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
			float head = radius * .36f;
			for (int i = 0; i < 4; i++)
			{
				int dx = i == 0 ? 1 : i == 1 ? -1 : 0;
				int dy = i == 2 ? 1 : i == 3 ? -1 : 0;
				PointF tip = new(cx + dx * radius, cy + dy * radius);
				PointF neck = new(tip.X - dx * head, tip.Y - dy * head);
				g.DrawLine(arrow, new PointF(cx, cy), tip);
				g.DrawLines(arrow, new[] { new PointF(neck.X - dy * head, neck.Y + dx * head), tip,
					new PointF(neck.X + dy * head, neck.Y - dx * head) });
			}
		}
		else if (idleImage != null)
		{
			// The two arrow illustrations have different transparent margins.
			Rectangle source = active ? new Rectangle(6, 7, 179, 178) : new Rectangle(18, 19, 155, 154);
			RectangleF glyph = new(cx - radius, cy - radius, 2 * radius, 2 * radius);
			g.DrawImage(active ? activeImage! : idleImage, glyph, source, GraphicsUnit.Pixel);
		}
		else
		{
			using Pen cross = new(active ? Color.Firebrick : ink, Math.Max(2, knob.Width * .105f))
				{ StartCap = LineCap.Round, EndCap = LineCap.Round };
			// Include the round caps in the same visible radius as the arrow tips.
			float offset = (radius - cross.Width / 2f) / MathF.Sqrt(2);
			g.DrawLine(cross, cx - offset, cy - offset, cx + offset, cy + offset);
			g.DrawLine(cross, cx + offset, cy - offset, cx - offset, cy + offset);
		}
	}

	private void DrawReload(Graphics g, Rectangle bounds)
	{
		if (bounds.Width < 24 || bounds.Height < 24) return;
		Rectangle track = ThemeSwitchVisual.GetTrackBounds(bounds);
		g.InterpolationMode = InterpolationMode.HighQualityBicubic;
		if (neo)
		{
			double travel = reloadPosition;
			bool engaged = draggingReload || travel > 0;
			Color hue = MixColor(engaged ? NeoTheme.Ink : hovered ? GetNeoHoverColor(SpanishTitle) : NeoTheme.Ink,
				Color.FromArgb(255, 48, 55), travel);
			using Pen stroke = new(hue, ThemeSwitchVisual.NeoStrokeWidth);
			using GraphicsPath capsule = VisualDesign.RoundedRectangle(track, track.Width / 2f);
			using SolidBrush wellFill = new(engaged ? MixColor(Color.Black, hue, .18 + .52 * travel) : Color.Black);
			g.FillPath(wellFill, capsule);
			g.DrawPath(stroke, capsule);
			Rectangle thumb = ThemeSwitchVisual.GetKnobBounds(track, travel);
			using SolidBrush thumbFill = new(engaged ? hue : Color.Black);
			g.FillEllipse(thumbFill, thumb);
			g.DrawEllipse(stroke, thumb);
			Rectangle arc = Rectangle.Inflate(thumb, -thumb.Width / 4, -thumb.Height / 4);
			if (engaged) stroke.Color = Color.Black;
			stroke.EndCap = LineCap.ArrowAnchor;
			g.DrawArc(stroke, arc, 0, 305);
			return;
		}
		g.DrawImage(reloadTrack!, track);
		double p = reloadPosition;
		Color green = Color.FromArgb(0, 185, 99);
		Color face = p < .5 ? MixColor(green, Color.DarkOrange, p * 2) : MixColor(Color.DarkOrange, Color.Red, p * 2 - 1);
		Color light = p < 1d/3 ? MixColor(green, Color.Gold, p * 3) : p < 2d/3 ? MixColor(Color.Gold, Color.DarkOrange, p * 3 - 1) : MixColor(Color.DarkOrange, Color.Red, p * 3 - 2);
		ThemeSwitchVisual.FillWell(g, track, draggingReload || p > 0 ? light : dark ? Color.Black : Color.White);

		Rectangle knob = ThemeSwitchVisual.GetKnobBounds(track, p);
		using LinearGradientBrush gloss = new(knob, ControlPaint.LightLight(face), ControlPaint.Dark(face), 65f);
		g.FillEllipse(gloss, knob);
		using Pen edge = new(ControlPaint.Dark(face), 1);
		g.DrawEllipse(edge, knob);
		Rectangle ring = Rectangle.Inflate(knob, -knob.Width / 4, -knob.Height / 4);
		using Pen arrow = new(Color.White, Math.Max(2, knob.Width / 14f)) { EndCap = LineCap.ArrowAnchor };
		g.DrawArc(arrow, ring, 0, 305);
	}

	private void PaintShootFooter(Graphics graphics, bool neo = false)
	{
		if (shootModeState == 0) return;
		string label = shootModeState == 1
			? isEnglish ? "CANVAS ACTIVE" : "LIENZO ACTIVADO"
			: isEnglish ? "FULL MODE" : "MODO COMPLETO";
		Rectangle bounds = neo ? new Rectangle(5, Height - 24, Width - 10, 21)
			: new Rectangle(8, Height - 23, Width - 16, 20);
		Color ink = neo ? NeoTheme.Ink : VisualDesign.SignatureBlue;
		using GraphicsPath shape = VisualDesign.RoundedRectangle(bounds, 5);
		using SolidBrush fill = new(neo ? NeoTheme.Surface : dark ? Color.FromArgb(31, 103, 175) : Color.FromArgb(24, 52, 95));
		using Pen outline = new(neo ? NeoTheme.Ink : ShootBlue, 1);
		graphics.FillPath(fill, shape);
		graphics.DrawPath(outline, shape);
		using Font font = new(neo ? NeoTheme.FontName : "Segoe UI", neo ? 6.6f : 6.5f, FontStyle.Bold, GraphicsUnit.Point);
		Color textColor = neo ? NeoTheme.Ink : Color.White;
		TextRenderer.DrawText(graphics, label, font, bounds, textColor,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
	}

	private static Color GetNeoHoverColor(string title) => NeoTheme.GetActionHoverColor(title);

	private string ThemeName => active ? (isEnglish ? "LIGHT" : "CLARO") : (isEnglish ? "DARK" : "OSCURO");

	private void PaintThemeFooter(Graphics graphics)
	{
		Rectangle bounds = new(8, Height - 23, Width - 16, 20);
		using GraphicsPath shape = VisualDesign.RoundedRectangle(bounds, 5);
		using SolidBrush fill = new(active ? Color.Khaki : Color.Black);
		using Pen outline = new(active ? Color.FromArgb(124, 119, 63) : Color.FromArgb(192, 199, 208), 1);
		using Font font = new(neo ? NeoTheme.FontName : "Segoe UI", 7.5f, FontStyle.Bold);
		graphics.FillPath(fill, shape);
		graphics.DrawPath(outline, shape);
		TextRenderer.DrawText(graphics, ThemeName, font, bounds, active ? Color.Black : Color.White,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
	}

	private static Font FitTitleFont(Graphics graphics, string text, float maxWidth)
	{
		for (float size = 9.2f; size >= 7.2f; size -= .25f)
		{
			Font candidate = new("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Point);
			if (graphics.MeasureString(text, candidate).Width <= maxWidth - 4f) return candidate;
			candidate.Dispose();
		}
		return new Font("Segoe UI", 7.2f, FontStyle.Bold, GraphicsUnit.Point);
	}

	private void UpdateAccessibleState()
	{
		if (SpanishTitle == "MODO NEO" && !FeaturePolicy.Allows(AccessShotFeature.NeoMode))
		{
			AccessibleDescription = UiText.Translate(FeaturePolicy.UpgradeMessageSpanishFor(AccessShotFeature.NeoMode), isEnglish);
			return;
		}
		if (SpanishTitle == "MODO SHOOT" && !FeaturePolicy.Allows(AccessShotFeature.ShootMode))
		{
			AccessibleDescription = UiText.Translate(FeaturePolicy.UpgradeMessageSpanishFor(AccessShotFeature.ShootMode), isEnglish);
			return;
		}
		if (SpanishTitle == "TEMA")
		{
			AccessibleDescription = isEnglish ? $"Current theme: {ThemeName}. Press to switch themes."
				: $"Tema actual: {ThemeName}. Pulsa para cambiar de tema.";
			return;
		}
		if (SpanishTitle == "MODO NEO")
		{
			AccessibleDescription = isEnglish
				? active ? "Turn off the terminal style." : "Use the terminal style for the app interface."
				: active ? "Desactivar el estilo de consola." : "Usar el estilo de consola en la interfaz.";
			return;
		}
		if (SpanishTitle != "MODO SHOOT") return;
		AccessibleDescription = shootModeState switch
		{
			1 => isEnglish ? "Canvas transparency is active. Select the center position to turn it off, or the top position for Full Mode."
				: "La transparencia del lienzo está activa. Selecciona el centro para desactivarla o la posición superior para Modo Completo.",
			2 => isEnglish ? "Full Mode is active. Select the center position to turn it off, or the bottom position for canvas transparency."
				: "El Modo Completo está activo. Selecciona el centro para desactivarlo o la posición inferior para transparentar el lienzo.",
			_ => isEnglish ? "Shoot Mode is off. Select the bottom position for canvas transparency or the top position for Full Mode."
				: "Modo Shoot está desactivado. Selecciona arriba para Modo Completo o abajo para transparentar el lienzo."
		};
	}
}
