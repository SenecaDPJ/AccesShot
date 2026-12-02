using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AccessShot;

internal static class VisualDesign
{
	public static readonly Color DesktopKey = Color.FromArgb(1, 2, 3);
	public static readonly Color SignatureBlue = Color.FromArgb(24, 52, 95);
	public static Color ToolbarFill(bool dark) => dark ? Color.Black : Color.FromArgb(222, 232, 239);
	public static Color CanvasFill(bool dark) => dark ? Color.FromArgb(20, 23, 30) : Color.FromArgb(235, 240, 245);
	public static Color ThemeText(bool dark) => dark ? Color.FromArgb(232, 238, 244) : Color.FromArgb(39, 51, 64);
	public static Color ShootSurface(bool dark, bool neo) => neo ? NeoTheme.Surface
		: dark ? Color.FromArgb(20, 25, 33) : Color.FromArgb(242, 247, 251);
	public static Color ShootBorder(bool dark, bool neo) => neo ? NeoTheme.Ink
		: dark ? Color.FromArgb(130, 174, 198, 220) : Color.FromArgb(150, 58, 86, 112);

	public static void DrawFrame(Graphics graphics, Rectangle bounds, bool dark = true)
	{
		Rectangle frameBounds = Rectangle.Inflate(bounds, -2, -2);
		if (frameBounds.Width < 24 || frameBounds.Height < 24) return;

		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		using GraphicsPath frame = RoundedRectangle(frameBounds, 10f);
		using Pen outline = new(dark ? Color.FromArgb(210, 222, 232, 242) : Color.FromArgb(150, 76, 94, 108), 1f);
		graphics.DrawPath(outline, frame);
	}

	public static void DrawScreenModeIcon(Graphics graphics, Rectangle bounds, bool showAllScreens, Color ink)
	{
		if (bounds.Width < 20 || bounds.Height < 16) return;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;

		float centerX = bounds.Left + bounds.Width / 2f;
		float standBaseY = bounds.Bottom - 1.5f;
		if (!showAllScreens)
		{
			RectangleF display = new(centerX - 14, bounds.Top + 1, 28, 16);
			DrawModernDisplay(graphics, display, ink, primary: true);
			DrawDisplayStand(graphics, display, standBaseY, ink, emphasis: true);
			return;
		}

		// Side screens sit behind the larger central display, with separate stands.
		RectangleF left = new(bounds.Left + 1, bounds.Top + 5, 17, 11);
		RectangleF right = new(bounds.Right - 18, bounds.Top + 5, 17, 11);
		RectangleF center = new(centerX - 10, bounds.Top + 1, 20, 15);
		DrawModernDisplay(graphics, left, ink, primary: false);
		DrawModernDisplay(graphics, right, ink, primary: false);
		DrawModernDisplay(graphics, center, ink, primary: true);
		DrawDisplayStand(graphics, left, standBaseY, ink, emphasis: false);
		DrawDisplayStand(graphics, right, standBaseY, ink, emphasis: false);
		DrawDisplayStand(graphics, center, standBaseY, ink, emphasis: true);
	}

	private static void DrawModernDisplay(Graphics graphics, RectangleF bounds, Color ink, bool primary)
	{
		Color outline = Color.FromArgb(primary ? 255 : 190, ink);
		Color screen = Color.FromArgb(primary ? 38 : 20, ink);
		using GraphicsPath shape = RoundedRectangle(bounds, Math.Min(3.5f, bounds.Height * .28f));
		using SolidBrush fill = new(screen);
		using Pen frame = new(outline, primary ? 1.65f : 1.35f) { LineJoin = LineJoin.Round };
		graphics.FillPath(fill, shape);
		graphics.DrawPath(frame, shape);

		float inset = Math.Min(3.4f, bounds.Width * .2f);
		using Pen interfaceLine = new(Color.FromArgb(primary ? 175 : 125, ink), 1f)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round
		};
		graphics.DrawLine(interfaceLine, bounds.Left + inset, bounds.Top + 3.2f, bounds.Right - inset, bounds.Top + 3.2f);
		if (primary && bounds.Width >= 19)
		{
			graphics.DrawLine(interfaceLine, bounds.Left + inset, bounds.Bottom - 3.5f, bounds.Left + bounds.Width * .42f, bounds.Bottom - 3.5f);
			graphics.DrawLine(interfaceLine, bounds.Left + bounds.Width * .55f, bounds.Bottom - 3.5f, bounds.Right - inset, bounds.Bottom - 3.5f);
		}
	}

	private static void DrawDisplayStand(Graphics graphics, RectangleF display, float baseY, Color ink, bool emphasis)
	{
		float centerX = display.Left + display.Width / 2f;
		float neckTop = display.Bottom - .5f;
		float baseTop = baseY - 2.5f;
		using Pen stand = new(Color.FromArgb(emphasis ? 235 : 165, ink), emphasis ? 1.55f : 1.15f)
		{
			StartCap = LineCap.Round,
			EndCap = LineCap.Round,
			LineJoin = LineJoin.Round
		};
		graphics.DrawLine(stand, centerX, neckTop, centerX, baseTop);
		graphics.DrawLine(stand, centerX - (emphasis ? 4.5f : 3.5f), baseY, centerX + (emphasis ? 4.5f : 3.5f), baseY);
	}

	public static void DrawGroupCaption(Graphics graphics, Rectangle bounds, string caption, bool dark)
	{
		using Font font = new("Segoe UI", 8.25f, FontStyle.Bold, GraphicsUnit.Point);
		TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
		Size measured = TextRenderer.MeasureText(graphics, caption, font, new Size(bounds.Width, bounds.Height), flags);
		int width = Math.Min(bounds.Width - 8, Math.Max(74, measured.Width + 22));
		Rectangle pill = new(bounds.Left + (bounds.Width - width) / 2, bounds.Top + 1, width, 22);
		using GraphicsPath path = RoundedRectangle(pill, 11f);
		using SolidBrush fill = new(dark ? Color.FromArgb(225, 27, 33, 41) : Color.FromArgb(244, 250, 252, 254));
		using Pen border = new(dark ? Color.FromArgb(205, 220, 228, 236) : Color.FromArgb(175, 105, 124, 140), 1f);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.FillPath(fill, path);
		graphics.DrawPath(border, path);
		TextRenderer.DrawText(graphics, caption, font, pill, ThemeText(dark),
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
	}

	public static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
	{
		float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
		GraphicsPath path = new();
		path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180f, 90f);
		path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270f, 90f);
		path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0f, 90f);
		path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90f, 90f);
		path.CloseFigure();
		return path;
	}

	public static void DrawMoveIcon(Graphics graphics, RectangleF bounds, Color ink)
	{
		float cx = bounds.Left + bounds.Width / 2f;
		float cy = bounds.Top + bounds.Height / 2f;
		using Pen pen = new(ink, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
		float arm = 17f;
		graphics.DrawLine(pen, cx - arm, cy, cx + arm, cy);
		graphics.DrawLine(pen, cx, cy - arm, cx, cy + arm);
		float head = 5f;
		graphics.DrawLine(pen, cx - arm, cy, cx - arm + head, cy - head);
		graphics.DrawLine(pen, cx - arm, cy, cx - arm + head, cy + head);
		graphics.DrawLine(pen, cx + arm, cy, cx + arm - head, cy - head);
		graphics.DrawLine(pen, cx + arm, cy, cx + arm - head, cy + head);
		graphics.DrawLine(pen, cx, cy - arm, cx - head, cy - arm + head);
		graphics.DrawLine(pen, cx, cy - arm, cx + head, cy - arm + head);
		graphics.DrawLine(pen, cx, cy + arm, cx - head, cy + arm - head);
		graphics.DrawLine(pen, cx, cy + arm, cx + head, cy + arm - head);
	}
}
