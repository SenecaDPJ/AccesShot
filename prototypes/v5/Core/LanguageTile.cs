using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class LanguageTile : Control
{
	private static readonly Color DividerColor = Color.FromArgb(8, 125, 255);
	private bool hovered;
	private bool isEnglish;
	private bool dark = true;
	private bool neo;
	private bool transparentSurface;

	public bool IsEnglish
	{
		get => isEnglish;
		set
		{
			if (isEnglish == value) return;
			isEnglish = value;
			UpdateAccessibleText();
			Invalidate();
		}
	}

	public event EventHandler? Activated;

	public LanguageTile()
	{
		Size = new Size(36, 120);
		Cursor = Cursors.Hand;
		TabStop = true;
		AccessibleRole = AccessibleRole.PushButton;
		BackColor = Color.Black;
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
		UpdateAccessibleText();
		Click += (_, e) => Activated?.Invoke(this, e);
	}

	public void SetTheme(bool useDarkTheme, bool useNeoTheme, bool useTransparentSurface = false)
	{
		dark = useDarkTheme;
		neo = useNeoTheme;
		transparentSurface = useTransparentSurface;
		BackColor = transparentSurface ? VisualDesign.DesktopKey : neo || dark ? Color.Black : Color.FromArgb(30, 38, 48);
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

		Rectangle bounds = new(0, 0, Width - 1, Height - 1);
		Color surface = transparentSurface ? VisualDesign.ShootSurface(dark, neo) : dark || neo ? Color.Black : Color.FromArgb(30, 38, 48);
		Color ink = neo ? (hovered ? NeoTheme.HoverInk : NeoTheme.Ink) : DividerColor;
		using SolidBrush background = new(hovered && !neo ? Color.FromArgb(24, 50, 82) : surface);
		using Pen border = new(ink, 1.4f);
		graphics.FillRectangle(background, bounds);
		graphics.DrawRectangle(border, bounds);

		int dividerY = Height - 18;
		if (neo && (hovered || Focused)) NeoTheme.DrawFrame(graphics, bounds, ink);
		using Pen divider = new(ink, 1f);
		graphics.DrawLine(divider, 1, dividerY, Width - 2, dividerY);

		string label = isEnglish ? "LANGUAGE" : "IDIOMA";
		float fontSize = isEnglish ? 6.5f : 8.5f;
		using Font labelFont = new(neo ? NeoTheme.FontName : "Verdana", fontSize, FontStyle.Bold, GraphicsUnit.Point);
		Color labelColor = neo ? ink : transparentSurface && !dark ? VisualDesign.ThemeText(dark: false) : Color.White;
		using SolidBrush labelBrush = new(labelColor);
		using StringFormat format = new(StringFormat.GenericTypographic)
		{
			Alignment = StringAlignment.Center,
			LineAlignment = StringAlignment.Center,
			FormatFlags = StringFormatFlags.NoWrap
		};
		float lineHeight = labelFont.GetHeight(graphics);
		float firstLineY = (dividerY - lineHeight * label.Length) / 2f;
		for (int i = 0; i < label.Length; i++)
		{
			RectangleF lineBounds = new(0, firstLineY + i * lineHeight, Width, lineHeight);
			graphics.DrawString(label[i].ToString(), labelFont, labelBrush, lineBounds, format);
		}

		Rectangle flag = new((Width - 22) / 2, dividerY + (Height - dividerY - 14) / 2, 22, 14);
		if (isEnglish) DrawUnitedKingdomFlag(graphics, flag);
		else DrawSpanishFlag(graphics, flag);
	}

	private void UpdateAccessibleText()
	{
		AccessibleName = isEnglish ? "Language: English" : "Idioma: Español";
		AccessibleDescription = isEnglish ? "Switch the application language to Spanish." : "Cambiar el idioma de la aplicación a inglés.";
	}

	private static void DrawSpanishFlag(Graphics graphics, Rectangle bounds)
	{
		using SolidBrush red = new(Color.FromArgb(170, 21, 27));
		using SolidBrush yellow = new(Color.FromArgb(241, 191, 0));
		graphics.FillRectangle(red, bounds);
		graphics.FillRectangle(yellow, bounds.X, bounds.Y + bounds.Height / 4, bounds.Width, bounds.Height / 2);
		using Pen outline = new(Color.FromArgb(180, 210, 215, 225), 0.7f);
		graphics.DrawRectangle(outline, bounds);
	}

	private static void DrawUnitedKingdomFlag(Graphics graphics, Rectangle bounds)
	{
		GraphicsState state = graphics.Save();
		graphics.SetClip(bounds);
		graphics.FillRectangle(Brushes.Navy, bounds);
		using (Pen diagonalWhite = new(Color.White, 5f))
		{
			graphics.DrawLine(diagonalWhite, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
			graphics.DrawLine(diagonalWhite, bounds.Right, bounds.Top, bounds.Left, bounds.Bottom);
		}
		using (Pen diagonalRed = new(Color.Firebrick, 2f))
		{
			graphics.DrawLine(diagonalRed, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
			graphics.DrawLine(diagonalRed, bounds.Right, bounds.Top, bounds.Left, bounds.Bottom);
		}
		graphics.FillRectangle(Brushes.White, bounds.X + bounds.Width * 2 / 5, bounds.Y, bounds.Width / 5, bounds.Height);
		graphics.FillRectangle(Brushes.White, bounds.X, bounds.Y + bounds.Height * 2 / 5, bounds.Width, bounds.Height / 5);
		graphics.FillRectangle(Brushes.Firebrick, bounds.X + bounds.Width * 9 / 20, bounds.Y, bounds.Width / 10, bounds.Height);
		graphics.FillRectangle(Brushes.Firebrick, bounds.X, bounds.Y + bounds.Height * 9 / 20, bounds.Width, bounds.Height / 10);
		graphics.Restore(state);
		using Pen outline = new(Color.FromArgb(180, 210, 215, 225), 0.7f);
		graphics.DrawRectangle(outline, bounds);
	}
}
