using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class ScreenModeButton : Control
{
	private bool hovered;
	private bool allScreensMode;
	private bool isEnglish;
	private bool dark = true;
	private bool neo;
	private bool transparentSurface;
	private string actionLabel = "Utilizar todas mis pantallas";

	private string DisplayLabel => Width >= 180 ? actionLabel : allScreensMode ? (isEnglish ? "One" : "Una") : (isEnglish ? "All" : "Todas");

	public bool AllScreensMode
	{
		get => allScreensMode;
		set
		{
			if (allScreensMode == value) return;
			allScreensMode = value;
			UpdateAccessibleText();
			Invalidate();
		}
	}

	public string ActionLabel
	{
		get => actionLabel;
		set
		{
			actionLabel = value;
			UpdateAccessibleText();
			Invalidate();
		}
	}

	public bool IsEnglish
	{
		get => isEnglish;
		set
		{
			if (isEnglish == value) return;
			isEnglish = value;
			UpdateAccessibleText();
		}
	}

	public event EventHandler? Activated;

	public ScreenModeButton()
	{
		Size = new Size(252, 42);
		BackColor = VisualDesign.ToolbarFill(dark);
		Cursor = Cursors.Hand;
		TabStop = true;
		AccessibleRole = AccessibleRole.PushButton;
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
		UpdateAccessibleText();
		Click += (_, e) => Activated?.Invoke(this, e);
	}

	public void SetTheme(bool useDarkTheme, bool useNeoTheme, bool useTransparentSurface = false)
	{
		dark = useDarkTheme;
		neo = useNeoTheme;
		transparentSurface = useTransparentSurface;
		BackColor = transparentSurface ? VisualDesign.DesktopKey : neo ? NeoTheme.Surface : VisualDesign.ToolbarFill(dark);
		Invalidate();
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
		Invalidate();
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button == MouseButtons.Left) { Focus(); Invalidate(); }
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if (e.KeyCode is not (Keys.Enter or Keys.Space)) return;
		Activated?.Invoke(this, EventArgs.Empty);
		e.Handled = true;
		e.SuppressKeyPress = true;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		if (Width < 52 || Height < 16) return;
		Rectangle bounds = new(1, 1, Width - 3, Height - 3);
		int iconHeight = Math.Min(26, Math.Max(14, Height - 12));
		int iconWidth = (int)Math.Round(iconHeight * 30d / 17d);
		Rectangle iconBounds = new(9, (Height - iconHeight) / 2, iconWidth, iconHeight);
		int textLeft = iconBounds.Right + 6;
		Rectangle textBounds = new(textLeft, 1, Width - textLeft - 7, Height - 2);
		if (neo)
		{
			Color ink = hovered ? NeoTheme.HoverInk : NeoTheme.Ink;
			using SolidBrush surface = new(NeoTheme.Surface);
			graphics.FillRectangle(surface, bounds);
			NeoTheme.DrawFrame(graphics, ClientRectangle, ink);
			VisualDesign.DrawScreenModeIcon(graphics, iconBounds, allScreensMode, ink);
			NeoTheme.DrawText(graphics, DisplayLabel, textBounds, 8, FontStyle.Bold, ink: ink);
			if (Focused || hovered) NeoTheme.DrawFrame(graphics, Rectangle.Inflate(ClientRectangle, -2, -2), ink);
			return;
		}
		using GraphicsPath pill = VisualDesign.RoundedRectangle(bounds, bounds.Height / 2f);
		using Pen outline = new(Focused ? VisualDesign.ThemeText(dark) : dark ? Color.FromArgb(210, 220, 228, 236) : Color.FromArgb(150, 76, 94, 108), Focused ? 1.8f : 1f);
		using SolidBrush fill = new(hovered ? VisualDesign.SignatureBlue
			: dark ? Color.FromArgb(25, 31, 39) : Color.FromArgb(248, 250, 252));
		graphics.FillPath(fill, pill);
		graphics.DrawPath(outline, pill);

		if (!dark && !hovered)
		{
			Rectangle yellowArea = allScreensMode
				? new Rectangle(textBounds.Left - 2, 3, textBounds.Width + 4, Height - 6)
				: new Rectangle(iconBounds.Left - 3, 3, iconBounds.Width + 6, Height - 6);
			using GraphicsPath backing = VisualDesign.RoundedRectangle(yellowArea, 5);
			using SolidBrush backingFill = new(Color.FromArgb(25, 31, 39));
			Rectangle inset = Rectangle.Inflate(bounds, -2, -2);
			using GraphicsPath innerPill = VisualDesign.RoundedRectangle(inset, inset.Height / 2f);
			var state = graphics.Save();
			graphics.SetClip(backing, CombineMode.Intersect);
			graphics.FillPath(backingFill, innerPill);
			graphics.Restore(state);
		}
		VisualDesign.DrawScreenModeIcon(graphics, iconBounds, allScreensMode, GetModeColor(allScreensMode));
		using Font font = FitLabelFont(graphics, textBounds.Width);
		Color textColor = GetModeColor(!allScreensMode);
		TextRenderer.DrawText(graphics, DisplayLabel, font, textBounds, textColor,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

		if (Focused)
		{
			Rectangle focusBounds = Rectangle.Inflate(bounds, -3, -3);
			using GraphicsPath focus = VisualDesign.RoundedRectangle(focusBounds, focusBounds.Height / 2f);
			using Pen focusPen = new(dark || hovered ? Color.White : VisualDesign.SignatureBlue, 1f) { DashStyle = DashStyle.Dot };
			graphics.DrawPath(focusPen, focus);
		}
	}

	private Color GetModeColor(bool allDisplays)
	{
		if (allDisplays)
			return dark || hovered ? Color.FromArgb(78, 210, 110) : Color.FromArgb(0, 120, 56);
		return Color.Yellow;
	}

	private Font FitLabelFont(Graphics graphics, int width)
	{
		for (float size = 9.5f; size >= 8f; size -= .25f)
		{
			Font candidate = new("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Point);
			if (graphics.MeasureString(DisplayLabel, candidate).Width <= width - 4) return candidate;
			candidate.Dispose();
		}
		return new Font("Segoe UI", 7f, FontStyle.Bold, GraphicsUnit.Point);
	}

	private void UpdateAccessibleText()
	{
		AccessibleName = actionLabel;
		AccessibleDescription = isEnglish
			? (allScreensMode ? "Switch from all displays to one display." : "Switch from one display to all displays.")
			: (allScreensMode ? "Cambiar de todas las pantallas a una pantalla." : "Cambiar de una pantalla a todas las pantallas.");
	}
}
