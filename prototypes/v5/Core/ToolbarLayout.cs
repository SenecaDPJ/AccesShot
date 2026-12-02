using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.Layout;

namespace AccessShot;

internal sealed partial class MainForm
{
	private readonly Label saveCaption = FooterLabel();
	private readonly Label foldCaption = FooterLabel();
	private static Label FooterLabel() => new() { Size = new Size(74, 17), TextAlign = ContentAlignment.MiddleCenter, BorderStyle = BorderStyle.FixedSingle };
	private static void PlaceFooter(Label label, Control button)
	{
		label.Parent = button.Parent;
		label.Location = new Point(button.Left + (button.Width - label.Width) / 2, button.Bottom + 1);
		label.BringToFront();
	}

	private readonly Panel sideLanguages = new();
	private readonly Panel sideViewport = new() { AutoScroll = true };
	private readonly LayoutCapsule layoutSelector = new();
	private readonly Button panelFold = LayoutButton();
	private readonly Button createFold = LayoutButton();
	private readonly Button modesFold = LayoutButton();
	private bool createOpen, modesOpen;
	private readonly Button optionsFold = LayoutButton();
	private int layoutMode = 1;
	private (Control control, Padding margin)[] normalControls = Array.Empty<(Control, Padding)>();

	private bool panelFolded;
	private bool optionsOpen;
	private Point CanvasStart => layoutMode == 1 ? new Point(0, headerPanel.Height) : new Point(layoutMode == 0 ? headerPanel.Width : GetPrimaryClientAnchor().Left - headerPanel.Left, layoutMode == 2 ? GetPrimaryClientAnchor().Top - headerPanel.Top : 0);

	private static Button LayoutButton() => new FoldButton();

	private void InitializeLayoutSelector()
	{
		normalControls = toolbar.Controls.Cast<Control>().Select(c => (c, c.Margin)).ToArray();
		headerPanel.Controls.AddRange(new Control[] { layoutSelector, panelFold });
		layoutSelector.Selected += _ => ShowUpgradePrompt(AccessShotFeature.ToolbarPosition);
		panelFold.Click += (_, _) => ShowUpgradePrompt(AccessShotFeature.ToolbarFolding);
	}

	private void UpdateSelectorStyle()
	{
		Color ink = neoMode ? NeoTheme.Ink : VisualDesign.ThemeText(dark);
		foreach (Button b in new[] { panelFold, createFold, modesFold, optionsFold })
		{
			b.BackColor = neoMode || dark ? Color.Black : VisualDesign.ToolbarFill(false);
			b.ForeColor = b.FlatAppearance.BorderColor = ink;
			((FoldButton)b).OrbitColor = neoMode ? NeoTheme.ApplicationAccent : dark ? NeoTheme.Palette[0] : NeoTheme.HoverInk;
		}
		((FoldButton)createFold).OrbitColor = dark || neoMode ? Color.DeepSkyBlue : Color.Teal;
		((FoldButton)modesFold).OrbitColor = dark || neoMode ? Color.Orchid : Color.DarkMagenta;
		((FoldButton)optionsFold).OrbitColor = dark || neoMode ? Color.Khaki : Color.SaddleBrown;
		createFold.Text = (createOpen ? "− " : "+ ") + T("CREAR");
		modesFold.Text = (modesOpen ? "− " : "+ ") + T("MODOS");
		saveCaption.Text = IsEnglish ? "SAVE" : "GUARDAR";
		foldCaption.Text = panelFolded ? (IsEnglish ? "EXPAND" : "AMPLIAR") : (IsEnglish ? "REDUCE" : "REDUCIR");
		foreach (Label caption in new[] { saveCaption, foldCaption })
		{
			caption.BackColor = dark || neoMode ? Color.Black : Color.White;
			caption.ForeColor = ink;
		}
		panelFold.Text = panelFolded ? "+" : "−";
		panelFold.AccessibleName = IsEnglish ? (panelFolded ? "Expand toolbar" : "Collapse toolbar") : (panelFolded ? "Desplegar botonera" : "Plegar botonera");
		MarkUpgradeControl(panelFold, AccessShotFeature.ToolbarFolding);
		MarkUpgradeControl(createFold, AccessShotFeature.ToolbarFolding);
		MarkUpgradeControl(modesFold, AccessShotFeature.ToolbarFolding);
		MarkUpgradeControl(optionsFold, AccessShotFeature.ToolbarFolding);
		optionsFold.Text = (optionsOpen ? "− " : "+ ") + T("OPCIONES");
		layoutSelector.Configure(layoutMode, dark, neoMode, IsEnglish);
		MarkUpgradeControl(layoutSelector, AccessShotFeature.ToolbarPosition);
		sideViewport.BackColor = toolbar.BackColor;
	}

	private static void SizeSideGroup(ActionGroup group, bool column, int width, int height)
	{
		var buttons = group.Buttons;
		buttons.FlowDirection = column ? FlowDirection.TopDown : FlowDirection.LeftToRight;
		foreach (ActionTile tile in buttons.Controls.OfType<ActionTile>()) tile.Size = new Size(width, height);
		var children = buttons.Controls.Cast<Control>().ToArray();
		int w(Control c) => c.Width + c.Margin.Horizontal;
		int h(Control c) => c.Height + c.Margin.Vertical;
		buttons.Size = new Size(column ? children.Max(w) : children.Sum(w), column ? children.Sum(h) : children.Max(h));
		group.Size = new Size(buttons.Width, buttons.Height + ActionGroup.CaptionHeight);
	}

	private void ArrangeNormalToolbar(Rectangle anchor)
	{
		toolbar.ManualRows = false;
		sideViewport.Visible = false;
		toolbar.Parent = headerUtilities.Parent = headerPanel;
		createFold.Parent = modesFold.Parent = optionsFold.Parent = sideLanguages.Parent = null;
		languageTile.Parent = toolbar;
		if (neoMode) neoPalette.Parent = neoModeButton?.Parent;
		toolbar.FlowDirection = FlowDirection.LeftToRight;
		toolbar.WrapContents = true;
		toolbar.Padding = new Padding(8);
		int utilityWidth = Math.Min(HeaderUtilityWidth, Math.Max(212, anchor.Width / 4));
		int actionsWidth = Math.Max(1, anchor.Width - utilityWidth - HeaderUtilityGap);
		int fixedWidth = languageTile.Width + normalControls.Sum(item => item.margin.Horizontal)
			+ toolbar.Padding.Horizontal + (neoMode ? neoPalette.Width + neoPalette.Margin.Horizontal : 0);
		int tileWidth = Math.Clamp((actionsWidth - fixedWidth) / 10 - ActionGroup.ButtonMarginWidth, 90, 112);
		for (int i = 0; i < normalControls.Length; i++)
		{
			var (control, margin) = normalControls[i];
			toolbar.Controls.SetChildIndex(control, i);
			control.Margin = margin;
			control.Visible = true;
			if (control is ActionGroup group) SizeSideGroup(group, false, tileWidth, 152);
		}
		toolbar.Visible = true;
		layoutSelector.Visible = panelFold.Visible = screenModeButton.Visible = true;
		toolbar.SetBounds(0, 0, actionsWidth, ActionGroup.CaptionHeight + ActionGroup.ButtonRowHeight + 16);
		toolbar.PerformLayout();
		int height = normalControls.Max(item => item.control.Bottom + item.margin.Bottom) + toolbar.Padding.Bottom;
		height = Math.Max(height, 20 + optionsHint.Height + layoutSelector.Height + screenModeButton.Height);
		toolbar.Height = height;
		headerPanel.SetBounds(anchor.Left, anchor.Top, anchor.Width, height);
		int contentRight = normalControls.Max(item => item.control.Right);
		int x = Math.Min(anchor.Width - utilityWidth, contentRight + HeaderUtilityGap);
		toolbar.Width = x;

		headerUtilities.SetBounds(x, 4, utilityWidth, height - 8);
		headerUtilities.Visible = true;
		headerUtilities.BringToFront();
		layoutSelector.BringToFront();
		LayoutHeaderUtilities();
	}
	private void ArrangeAlternateToolbar(Rectangle anchor)
	{
		panelFold.Size = backupButton.Size;
		ArrangeNormalToolbar(anchor);
		UpdateSelectorStyle();
		PlaceFooter(foldCaption, panelFold);
		panelFold.BringToFront();
	}
}

internal sealed class ToolbarPanel : FlowLayoutPanel
{
	// In a sidebar the section header and its content occupy explicit rows.
	// Native control z-order may change when children are shown or reparented.
	private sealed class FixedRowLayout : LayoutEngine { }
	private static readonly FixedRowLayout fixedRows = new();
	internal bool ManualRows { get; set; }
	public override LayoutEngine LayoutEngine => ManualRows ? fixedRows : base.LayoutEngine;
}

internal sealed class LayoutCapsule : Button
{
	private readonly SwitchSlide slide;
	private int mode;
	private bool dark, neo, english;
	private bool upgradeLocked;
	public bool UpgradeLocked
	{
		get => upgradeLocked;
		set { if (upgradeLocked == value) return; upgradeLocked = value; Invalidate(); }
	}
	public event Action<int>? Selected;
	private readonly bool screens;
	private int Count => screens ? 2 : 3;
	public LayoutCapsule(bool screens = false)
	{
		this.screens = screens;
		Cursor = Cursors.Hand;
		feedback.Tick += (_, _) => { if (Environment.TickCount64 - clickedAt >= (AnimationPolicy.LowCost ? 240 : 220)) feedback.Stop(); Invalidate(); };
		Size = new Size(100, 78);
		SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
		slide = new SwitchSlide(Invalidate, screens ? 0 : .5, binary: true, capsule: true);
	}
	public void Configure(int next, bool useDark, bool useNeo, bool en)
	{
		mode = next; dark = useDark; neo = useNeo; english = en;
		AccessibleName = (screens ? (en ? "Screens – " : "Pantallas – ") : (en ? "Toolbar layout – " : "Distribución de la botonera – ")) + Footer;
		slide.SetPosition(mode / (double)(Count - 1), true);
		Invalidate();
	}
	private string Footer => screens ? (mode == 0 ? (english ? "PRIMARY" : "PRINCIPAL") : (english ? "ALL" : "TODAS")) : mode switch { 0 => english ? "LEFT" : "IZQUIERDA", 2 => english ? "RIGHT" : "DERECHA", _ => english ? "TOP" : "ARRIBA" };
	private readonly Timer feedback = new() { Interval = AnimationPolicy.FrameInterval(16) };
	private long clickedAt;
	private bool hovered;
	protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
	protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
	private int? pressedPosition;
	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (!screens && e.Button == MouseButtons.Left) pressedPosition = Math.Clamp(e.X * Count / Width, 0, Count - 1);
		base.OnMouseDown(e);
	}
	protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressedPosition = null; }
	protected override bool ProcessCmdKey(ref Message msg, Keys key)
	{
		if (key != Keys.Left && key != Keys.Right) return base.ProcessCmdKey(ref msg, key);
		Selected?.Invoke(Math.Clamp(mode + (key == Keys.Left ? -1 : 1), 0, Count - 1));
		return true;
	}
	protected override void OnClick(EventArgs e)
	{
		if (AnimationPolicy.Enabled)
		{
			clickedAt = Environment.TickCount64;
			feedback.Start();
		}
		base.OnClick(e);
		int next = pressedPosition ?? (mode + 1) % Count;
		if (next != mode || (!screens && !FeaturePolicy.Allows(AccessShotFeature.ToolbarPosition)))
			Selected?.Invoke(next);
	}
	protected override void OnPaint(PaintEventArgs e)
	{
		var g = e.Graphics;
		g.Clear(Parent?.BackColor ?? BackColor);
		g.SmoothingMode = SmoothingMode.AntiAlias;
		Color accent = screens ? Color.FromArgb(23, 151, 135) : Color.FromArgb(82, 103, 201);
		if (hovered) accent = screens ? Color.FromArgb(0, 183, 158) : Color.FromArgb(112, 113, 248);
		Color edge = neo ? (hovered ? NeoTheme.HoverInk : NeoTheme.Ink) : dark ? ControlPaint.Light(accent, .45f) : ControlPaint.Dark(accent, .12f);
		var trackState = g.Save();
		g.TranslateTransform(0, 19);
		using var track = VisualDesign.RoundedRectangle(new Rectangle(2, 2, 95, 34), 17);
		using var fill = new LinearGradientBrush(new Rectangle(0, 0, 100, 38), neo ? Color.Black : dark ? ControlPaint.DarkDark(accent) : ControlPaint.LightLight(accent), neo ? Color.Black : dark ? Color.Black : Color.White, 90f);
		using var pen = new Pen(edge, neo ? 1 : 2);
		if (neo || hovered || slide.Moving) g.FillPath(fill, track);
		else g.FillPath(dark ? Brushes.Black : Brushes.White, track);
		if (hovered)
		{
			using var hotFill = new SolidBrush(neo ? ControlPaint.DarkDark(NeoTheme.HoverInk) : ControlPaint.Dark(accent));
			g.FillPath(hotFill, track);
			pen.Color = neo ? NeoTheme.HoverInk : Color.White;
		}
		g.DrawPath(pen, track);
		using var guide = new Pen(Color.FromArgb(neo ? 140 : 110, edge), 1);
		g.DrawLine(guide, 19, 19, 79, 19);
		for (int i = 0; i < Count; i++)
		{
			int stop = 19 + i * 60 / (Count - 1);
			if (screens) g.DrawEllipse(guide, stop - 3, 16, 6, 6);
			else g.DrawLine(guide, stop, 15, stop, 23);
		}
		int x = 5 + (int)Math.Round(slide.Position * 60);
		using var knob = new LinearGradientBrush(new Rectangle(x,5,28,28),
			neo ? Color.Black : accent, neo ? Color.Black : ControlPaint.DarkDark(accent), 90f);
		if (feedback.Enabled && AnimationPolicy.Enabled)
		{
			double duration = AnimationPolicy.LowCost ? 240d : 220d;
			double t = Math.Clamp((Environment.TickCount64 - clickedAt) / duration, 0, 1);
			float scale = 1f - .17f * (float)Math.Sin(t * Math.PI);
			g.TranslateTransform(x + 14, 19);
			g.ScaleTransform(scale, scale);
			g.TranslateTransform(-x - 14, -19);
		}
		g.FillEllipse(knob,x,5,28,28);
		g.DrawEllipse(pen,x,5,28,28);
		Color ink = neo ? edge : Color.White;
		using var glyph = new Pen(ink, 1.6f) { LineJoin = LineJoin.Round };
		if (screens)
		{
			if (mode == 1) g.DrawRectangle(glyph,x+11,11,12,9);
			var display = new Rectangle(x+(mode == 1 ? 4 : 6), mode == 1 ? 15 : 12, mode == 1 ? 14 : 16, 10);
			g.FillRectangle(knob, display);
			g.DrawRectangle(glyph, display);
			int center = display.Left + display.Width / 2;
			g.DrawLine(glyph, center, display.Bottom, center, display.Bottom+3);
			g.DrawLine(glyph, center-4, display.Bottom+3, center+4, display.Bottom+3);
		}
		else
		{
			g.DrawRectangle(glyph,x+6,12,16,14);
			using var dock = new SolidBrush(ink);
			var strip = mode switch
			{
				0 => new Rectangle(x+8,14,4,10),
				2 => new Rectangle(x+16,14,4,10),
				_ => new Rectangle(x+8,14,12,3)
			};
			g.FillRectangle(dock,strip);
		}		g.Restore(trackState);
		TextRenderer.DrawText(g,screens ? (english ? "SCREENS" : "PANTALLAS") : english ? "POSITION" : "POSICIÓN",Font,new Rectangle(0,0,Width,19),neo ? edge : VisualDesign.ThemeText(dark), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
		{
			var r = new Rectangle(2,57,95,18);
			using var badge = new SolidBrush(neo || dark ? Color.Black : Color.White);
			g.FillRectangle(badge,r); g.DrawRectangle(pen,r);
			TextRenderer.DrawText(g,Footer,Font,r,hovered || neo ? edge : VisualDesign.ThemeText(dark),TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
		}
		if (UpgradeLocked)
		{
			using SolidBrush veil = new(Color.FromArgb(112, 78, 85, 93));
			g.FillRectangle(veil, ClientRectangle);
		}
		if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,ClientRectangle);
	}
	protected override void Dispose(bool disposing) { if (disposing) { slide.Dispose(); feedback.Dispose(); } base.Dispose(disposing); }
}
