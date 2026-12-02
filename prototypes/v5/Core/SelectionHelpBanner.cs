using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class SelectionHelpBanner : Control
{
	private const int HoldMs = 5000;
	private const int TextInset = 16;
	private const TextFormatFlags TextFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
	private readonly System.Windows.Forms.Timer timer = new();
	private bool isEnglish;
	private bool neo;
	private long shownAt;
	private double evaporation;
	private Rectangle anchor;

	private string Title => Translate("PARA HACER LA SELECCIÓN MÚLTIPLE");
	private string DragTip => Translate("Haz clic izquierdo en el lienzo, mantén y arrastra.");
	private string ClickTip => Translate("Haz clic en los elementos y mantén pulsado Control.");

	public SelectionHelpBanner()
	{
		Visible = false;
		TabStop = false;
		BackColor = VisualDesign.SignatureBlue;
		AccessibleRole = AccessibleRole.Alert;
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
		timer.Tick += Advance;
	}

	public void SetLanguage(bool english)
	{
		isEnglish = english;
		AccessibleName = Title;
		AccessibleDescription = $"{DragTip} {ClickTip}";
		Invalidate();
	}

	public void SetNeo(bool enabled)
	{
		neo = enabled;
		BackColor = neo ? NeoTheme.Surface : VisualDesign.SignatureBlue;
		Invalidate();
	}

	public void ShowBriefly()
	{
		timer.Stop();
		shownAt = Environment.TickCount64;
		evaporation = 0;
		UpdatePosition();
		UpdateShape();
		Visible = true;
		timer.Interval = HoldMs;
		timer.Start();
	}

	public void Dismiss()
	{
		timer.Stop();
		Visible = false;
		evaporation = 0;
		Region = null;
	}

	public void PlaceAt(Rectangle bounds)
	{
		anchor = bounds;
		UpdatePosition();
	}

	private void UpdatePosition()
	{
		if (anchor.IsEmpty) return;
		int rise = AnimationPolicy.ContinuousEffects ? (int)Math.Round(14 * evaporation) : 0;
		int top = Math.Max(0, anchor.Top - rise);
		SetBounds(anchor.Left, top, anchor.Width, anchor.Height);
	}

	private void Advance(object? sender, EventArgs e)
	{
		long remainingHold = HoldMs - (Environment.TickCount64 - shownAt);
		if (remainingHold > 0)
		{
			timer.Interval = (int)remainingHold;
			return;
		}
		if (!AnimationPolicy.Enabled)
		{
			Dismiss();
			return;
		}

		int fadeDuration = AnimationPolicy.HelpFadeDurationMs;
		double progress = Math.Clamp(-remainingHold / (double)fadeDuration, 0, 1);
		if (progress >= 1)
		{
			Dismiss();
			return;
		}

		timer.Interval = AnimationPolicy.FrameInterval(16);
		evaporation = progress * progress * (3 - 2 * progress);
		UpdatePosition();
		UpdateShape();
		Invalidate();
	}

	protected override void OnSizeChanged(EventArgs e)
	{
		base.OnSizeChanged(e);
		UpdateShape();
	}

	private void UpdateShape()
	{
		if (Width < 6 || Height < 6) return;
		using GraphicsPath outline = VisualDesign.RoundedRectangle(new RectangleF(2, 2, Width - 4, Height - 4), 16);
		Region shape = new(outline);
		if (evaporation > 0 && AnimationPolicy.ContinuousEffects)
		{
			// Uneven strips retreat upward, revealing the canvas beneath the badge.
			using Region mask = new();
			mask.MakeEmpty();
			const int stripWidth = 12;
			for (int x = 0; x < Width; x += stripWidth)
			{
				double stagger = ((x / stripWidth * 17) % 11 - 5) * Math.Sin(Math.PI * evaporation);
				int visibleHeight = (int)Math.Round(Height * (1 - evaporation) + stagger);
				if (visibleHeight > 0) mask.Union(new Rectangle(x, 0, stripWidth, visibleHeight));
			}
			shape.Intersect(mask);
		}
		Region = shape;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		int width = Width - TextInset * 2;
		if (width <= 0 || Height < 6) return;
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		using GraphicsPath outline = VisualDesign.RoundedRectangle(new RectangleF(3, 3, Width - 6, Height - 6), 15);
		using Pen border = new(Fade(neo ? NeoTheme.HoverInk : Color.FromArgb(139, 185, 236)), 1.4f);
		graphics.DrawPath(border, outline);
		using Font heading = FitFont(graphics, Title, width, 14.5f, 8.5f, FontStyle.Bold);
		using Font detail = FitFont(graphics, DragTip, width, 10f, 7.5f, FontStyle.Regular, ClickTip);
		Color ink = Fade(neo ? NeoTheme.HoverInk : Color.White);
		const TextFormatFlags draw = TextFlags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
		TextRenderer.DrawText(graphics, Title, heading, new Rectangle(TextInset, 15, width, 28), ink, draw);
		TextRenderer.DrawText(graphics, DragTip, detail, new Rectangle(TextInset, 52, width, 20), ink, draw);
		TextRenderer.DrawText(graphics, ClickTip, detail, new Rectangle(TextInset, 73, width, 20), ink, draw);
	}

	private Color Fade(Color color)
	{
		Color surface = BackColor;
		return Color.FromArgb(
			(int)Math.Round(color.R + (surface.R - color.R) * evaporation),
			(int)Math.Round(color.G + (surface.G - color.G) * evaporation),
			(int)Math.Round(color.B + (surface.B - color.B) * evaporation));
	}

	private Font FitFont(Graphics graphics, string first, int width, float size, float minimum, FontStyle style, string? second = null)
	{
		string family = neo ? NeoTheme.FontName : "Segoe UI";
		Size unbounded = new(int.MaxValue, int.MaxValue);
		for (; size > minimum; size -= .5f)
		{
			Font candidate = new(family, size, style);
			if (TextRenderer.MeasureText(graphics, first, candidate, unbounded, TextFlags).Width <= width &&
				(second == null || TextRenderer.MeasureText(graphics, second, candidate, unbounded, TextFlags).Width <= width)) return candidate;
			candidate.Dispose();
		}
		return new Font(family, minimum, style);
	}

	private string Translate(string text) => UiText.Translate(text, isEnglish);

	protected override void WndProc(ref Message message)
	{
		const int HitTest = 0x0084;
		const int Transparent = -1;
		if (message.Msg == HitTest)
		{
			message.Result = (IntPtr)Transparent;
			return;
		}
		base.WndProc(ref message);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing) timer.Dispose();
		base.Dispose(disposing);
	}
}
