using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AccessShot;

internal static class NeoTheme
{
	public static readonly Color[] Palette = { Color.FromArgb(85, 255, 85), Color.Cyan, Color.DeepSkyBlue,
		Color.Gold, Color.Orange, Color.Salmon, Color.HotPink, Color.Plum, Color.White };
	public static Color Ink { get; private set; } = Palette[0];
	public static void SelectInk(int argb)
	{
		Color next = Array.Find(Palette, c => c.ToArgb() == argb);
		if (next.IsEmpty) next = Palette[0];
		if (next == Ink) return;
		Ink = next;
		MenuRenderer = CreateMenuRenderer(Ink);
	}
	public static readonly Color HoverInk = Color.FromArgb(22, 139, 255);
	public static readonly Color ApplicationAccent = Color.FromArgb(255, 150, 61);
	public static readonly Color UrlAccent = Color.FromArgb(104, 205, 255);
	public static readonly Color LabelAccent = Color.FromArgb(255, 121, 191);
	public static readonly Color Surface = Color.Black;
	public const string FontName = "Consolas";
	private static ToolStripRenderer MenuRenderer = CreateMenuRenderer(Ink);

	private sealed class MenuColors : ProfessionalColorTable
	{
		private readonly Color accent;
		public MenuColors(Color accent) => this.accent = accent;
		public override Color ToolStripDropDownBackground => Surface;
		public override Color ImageMarginGradientBegin => Surface;
		public override Color ImageMarginGradientMiddle => Surface;
		public override Color ImageMarginGradientEnd => Surface;
		public override Color MenuBorder => accent;
		public override Color MenuItemBorder => accent;
		public override Color MenuItemSelected => Surface;
		public override Color MenuItemSelectedGradientBegin => Surface;
		public override Color MenuItemSelectedGradientEnd => Surface;
		public override Color SeparatorDark => accent;
		public override Color SeparatorLight => Surface;
	}

	private static ToolStripRenderer CreateMenuRenderer(Color accent)
	{
		ToolStripProfessionalRenderer renderer = new(new MenuColors(accent)) { RoundedEdges = false };
		renderer.RenderArrow += (_, e) => e.ArrowColor = accent;
		return renderer;
	}

	private enum WindowAttribute : uint
	{
		BorderColor = 34,
		CaptionColor = 35,
		TextColor = 36
	}

	[DllImport("dwmapi.dll", ExactSpelling = true)]
	private static extern int DwmSetWindowAttribute(IntPtr window, WindowAttribute attribute, ref uint value, uint size);

	public static Color GetActionHoverColor(string title) => title switch
	{
		"MODO MOVER" => Color.Yellow,
		"MODO ELIMINAR" or "ELIMINAR" => Color.FromArgb(255, 75, 88),
		"APLICACIÓN" => ApplicationAccent,
		"URL" => UrlAccent,
		"ETIQUETA" => LabelAccent,
		_ => HoverInk
	};

	public static Color GetEntryAccent(EntryKind kind) => kind switch
	{
		EntryKind.Application => ApplicationAccent,
		EntryKind.Url => UrlAccent,
		EntryKind.Label => LabelAccent,
		_ => Ink
	};

	public static void ApplyCaption(Form form, bool enabled) => ApplyCaption(form, enabled, Ink);

	public static void ApplyCaption(Form form, bool enabled, Color accent, Color? background = null)
	{
		if (!form.IsHandleCreated || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
		const uint systemDefault = 0xFFFFFFFF;
		uint ink = enabled ? (uint)ColorTranslator.ToWin32(accent) : systemDefault;
		uint surface = enabled ? (uint)ColorTranslator.ToWin32(background ?? Surface) : systemDefault;
		uint border = background == Color.White ? surface : ink;
		DwmSetWindowAttribute(form.Handle, WindowAttribute.BorderColor, ref border, sizeof(uint));
		DwmSetWindowAttribute(form.Handle, WindowAttribute.CaptionColor, ref surface, sizeof(uint));
		DwmSetWindowAttribute(form.Handle, WindowAttribute.TextColor, ref ink, sizeof(uint));
	}

	public static void ApplyDialog(Form dialog) => ApplyDialog(dialog, Ink);

	public static void ApplyDialog(Form dialog, Color accent)
	{
		StyleControls(dialog, accent);
		dialog.HandleCreated += (_, _) => ApplyCaption(dialog, true, accent);
		ApplyCaption(dialog, true, accent);
	}

	public static void ApplyMenu(ToolStripDropDown menu, bool enabled, Color? accentOverride = null)
	{
		if (!enabled && !ReferenceEquals(menu.Renderer, MenuRenderer)) return;
		Color accent = accentOverride ?? Ink;
		if (enabled) menu.Renderer = accentOverride.HasValue ? CreateMenuRenderer(accent) : MenuRenderer;
		else menu.RenderMode = ToolStripRenderMode.ManagerRenderMode;
		menu.BackColor = enabled ? Surface : Color.Empty;
		menu.ForeColor = enabled ? accent : Color.Empty;
		foreach (ToolStripItem item in menu.Items)
		{
			item.ForeColor = enabled ? accent : Color.Empty;
			if (item is ToolStripDropDownItem submenu && submenu.HasDropDownItems)
				ApplyMenu(submenu.DropDown, enabled, accentOverride);
		}
	}

	private static void StyleControls(Control control, Color accent)
	{
		control.BackColor = Surface;
		control.ForeColor = accent;
		if (control is Button button)
		{
			button.FlatStyle = FlatStyle.Flat;
			button.UseVisualStyleBackColor = false;
			button.FlatAppearance.BorderColor = accent;
			button.FlatAppearance.MouseOverBackColor = accent;
			button.FlatAppearance.MouseDownBackColor = accent;
			button.MouseEnter += (_, _) => button.ForeColor = Color.Black;
			button.MouseLeave += (_, _) => button.ForeColor = accent;
		}
		else if (control is CheckBox checkBox)
		{
			checkBox.FlatStyle = FlatStyle.Flat;
			checkBox.UseVisualStyleBackColor = false;
			checkBox.MouseEnter += (_, _) => checkBox.ForeColor = accent;
			checkBox.MouseLeave += (_, _) => checkBox.ForeColor = accent;
		}
		else if (control is ComboBox comboBox)
		{
			comboBox.FlatStyle = FlatStyle.Flat;
		}
		else if (control is TextBoxBase textBox)
		{
			textBox.BorderStyle = BorderStyle.FixedSingle;
		}

		// Keep the dialog's layout font and use monospace on its text controls.
		if (control is Label or ButtonBase or TextBoxBase or ListControl or ListView or NumericUpDown)
		{
			Font font = new(FontName, control.Font.SizeInPoints, control.Font.Style);
			control.Font = font;
			control.Disposed += (_, _) => font.Dispose();
		}
		foreach (Control child in control.Controls) StyleControls(child, accent);
	}

	public static void DrawFrame(Graphics graphics, Rectangle bounds, Color? ink = null)
	{
		bounds.Inflate(-2, -2);
		if (bounds.Width < 2 || bounds.Height < 2) return;
		using Pen pen = new(ink ?? Ink);
		graphics.DrawRectangle(pen, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
	}

	public static void DrawText(Graphics graphics, string text, Rectangle bounds, float size, FontStyle style = FontStyle.Regular,
		TextFormatFlags alignment = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, Color? ink = null)
	{
		using Font font = new(FontName, size, style);
		TextRenderer.DrawText(graphics, text, font, bounds, ink ?? Ink,
			alignment | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
	}

	public static void DrawTerminal(Graphics graphics, Rectangle bounds, Color ink, bool active)
	{
		float scale = Math.Min(1f, Math.Min((bounds.Width - 4) / 62f, (bounds.Height - 4) / 45f));
		if (scale <= 0) return;
		var state = graphics.Save();
		graphics.TranslateTransform(bounds.Left + (bounds.Width - 62 * scale) / 2, bounds.Top + (bounds.Height - 45 * scale) / 2);
		graphics.ScaleTransform(scale, scale);
		const int x = 0, y = 0, width = 62, height = 45;
		using Pen pen = new(ink, 1.5f) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
		graphics.DrawRectangle(pen, x, y, width, height);
		graphics.DrawLine(pen, x, y + 9, x + width, y + 9);
		graphics.DrawLines(pen, new[] { new Point(x + 12, y + 19), new Point(x + 20, y + 25), new Point(x + 12, y + 31) });
		graphics.DrawLine(pen, x + 25, y + 32, x + 37, y + 32);
		if (active)
		{
			graphics.DrawLine(pen, x + 43, y + 20, x + 41, y + 32);
			graphics.DrawLine(pen, x + 49, y + 20, x + 47, y + 32);
			graphics.DrawLine(pen, x + 40, y + 24, x + 50, y + 24);
			graphics.DrawLine(pen, x + 39, y + 29, x + 49, y + 29);
		}
		graphics.Restore(state);
	}

	public static void DrawActionIcon(Graphics g, Rectangle bounds, string title, bool lidOpen, Color ink)
	{
		if (bounds.Width < 8 || bounds.Height < 8) return;
		var state = g.Save();
		try
		{
			float scale = Math.Min(1f, Math.Min(bounds.Width, bounds.Height) / 56f);
			g.TranslateTransform(bounds.Left + bounds.Width / 2f, bounds.Top + bounds.Height / 2f);
			g.ScaleTransform(scale, scale);
			using Pen pen = new(ink, 1.8f) { StartCap = System.Drawing.Drawing2D.LineCap.Round,
				EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
			using SolidBrush solid = new(ink);
			switch (title)
			{
				case "APLICACIÓN":
					using (var window = VisualDesign.RoundedRectangle(new RectangleF(-23, -17, 46, 34), 4))
						g.DrawPath(pen, window);
					g.DrawLine(pen, -22, -8, 22, -8);
					for (int x = -17; x <= -7; x += 5) g.FillEllipse(solid, x, -14, 2.5f, 2.5f);
					g.DrawRectangle(pen, -16, -2, 11, 12);
					g.DrawLine(pen, 1, 0, 15, 0);
					g.DrawLine(pen, 1, 7, 10, 7);
					break;
				case "URL":
					g.RotateTransform(-38);
					// Two open-ended links with an uninterrupted connecting stroke.
					g.DrawArc(pen, -25, -8, 16, 16, 90, 180);
					g.DrawLine(pen, -17, -8, -6, -8);
					g.DrawLine(pen, -17, 8, -6, 8);
					g.DrawArc(pen, -14, -8, 16, 16, 270, 65);
					g.DrawArc(pen, -14, -8, 16, 16, 25, 65);
					g.DrawArc(pen, 9, -8, 16, 16, -90, 180);
					g.DrawLine(pen, 6, -8, 17, -8);
					g.DrawLine(pen, 6, 8, 17, 8);
					g.DrawArc(pen, -2, -8, 16, 16, 90, 65);
					g.DrawArc(pen, -2, -8, 16, 16, 205, 65);
					g.DrawLine(pen, -9, 0, 9, 0);
					break;
				case "ETIQUETA":
					g.RotateTransform(-22);
					g.DrawPolygon(pen, new Point[] { new(-23, 0), new(-12, -13), new(21, -13), new(21, 13), new(-12, 13) });
					g.DrawEllipse(pen, -15, -2, 4, 4);
					g.DrawLine(pen, -3, -4, 13, -4);
					g.DrawLine(pen, -3, 4, 8, 4);
					break;
				case "ELIMINAR":
					// Coordinates follow the original 192px pedal-bin illustrations.
					g.ScaleTransform(.32f, .32f);
					g.TranslateTransform(-96, lidOpen ? -96 : -112);
					using (Pen red = new(Color.FromArgb(255, 66, 78), 4f) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round })
					{
						g.DrawLine(red, 40, lidOpen ? 72 : 64, 40, 163);
						g.DrawLine(red, 151, lidOpen ? 72 : 64, 151, 163);
						g.DrawArc(red, 40, 149, 111, 29, 0, 68);
						g.DrawArc(red, 40, 149, 111, 29, 112, 68);
						if (lidOpen)
						{
							g.DrawEllipse(red, 41, 55, 109, 28);
							var lid = g.Save();
							g.TranslateTransform(95, 34);
							g.RotateTransform(-7);
							g.DrawArc(red, -57, -24, 114, 42, 180, 180);
							g.DrawLine(red, -57, -3, -57, 6);
							g.DrawLine(red, 57, -3, 57, 6);
							g.DrawEllipse(red, -57, -10, 114, 32);
							g.Restore(lid);
						}
						else
						{
							g.DrawEllipse(red, 41, 40, 110, 31);
							g.DrawArc(red, 41, 57, 110, 26, 0, 180);
							g.DrawLine(red, 41, 55, 41, 70);
							g.DrawLine(red, 151, 55, 151, 70);
						}
						using var pedal = VisualDesign.RoundedRectangle(new RectangleF(78, 156, 37, 22), 5);
						g.DrawPath(red, pedal);
						g.DrawLine(red, 85, 165, 108, 165);
					}
					break;
			}
		}
		finally { g.Restore(state); }
	}

	public static void DrawSelectionCross(Graphics graphics, Rectangle bounds, bool active, Color ink)
	{
		float x = bounds.Left + bounds.Width / 2f;
		float y = bounds.Top + bounds.Height / 2f;
		using Pen pen = new(ink, active ? 3 : 2)
		{
			StartCap = System.Drawing.Drawing2D.LineCap.Round,
			EndCap = System.Drawing.Drawing2D.LineCap.Round,
			LineJoin = System.Drawing.Drawing2D.LineJoin.Round
		};
		using Pen accent = new(ink, 1.5f)
		{
			StartCap = System.Drawing.Drawing2D.LineCap.Round,
			EndCap = System.Drawing.Drawing2D.LineCap.Round
		};
		for (int dx = -1; dx <= 1; dx += 2)
		{
			for (int dy = -1; dy <= 1; dy += 2)
			{
				graphics.DrawLines(pen, new[]
				{
					new PointF(x + dx * 11, y + dy * 19),
					new PointF(x + dx * 19, y + dy * 19),
					new PointF(x + dx * 19, y + dy * 11)
				});
				if (active)
				{
					graphics.DrawLine(accent, x + dx * 6, y + dy * 12, x + dx * 8, y + dy * 15);
					graphics.DrawLine(accent, x + dx * 12, y + dy * 6, x + dx * 15, y + dy * 8);
				}
			}
		}
		graphics.DrawLine(pen, x - 7, y - 7, x + 7, y + 7);
		graphics.DrawLine(pen, x - 7, y + 7, x + 7, y - 7);
	}
}
