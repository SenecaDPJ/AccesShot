using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class ModeWarningBanner : Control
{
	public const int BannerHeight = 108;
	private const int TextLeft = 68;
	private const int RightPadding = 18;
	private const TextFormatFlags TextFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
	private bool moveMode;
	private bool isEnglish;
	private bool neo;

	private string TitleText => UiText.Translate(
		moveMode ? "MODO MOVER ACTIVO" : "¡CUIDADO! Estás eliminando accesos", isEnglish);

	private string SubtitleText => UiText.Translate(
		moveMode
			? "Desactiva el MODO MOVER pulsando de nuevo el botón"
			: "Desactiva el MODO ELIMINAR pulsando de nuevo el botón", isEnglish);

	private string SelectionColorText => UiText.Translate(
		moveMode ? "Los elementos seleccionados se pondrán en verde."
			: "Los elementos seleccionados se pondrán en rojo.", isEnglish);

	public ModeWarningBanner()
	{
		Size = new Size(600, BannerHeight);
		BackColor = VisualDesign.CanvasFill(true);
		AccessibleRole = AccessibleRole.Alert;
		TabStop = false;
		Visible = false;
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
	}

	public void SetMode(bool moving, bool deleting, bool english, Color surfaceColor)
	{
		moveMode = moving;
		isEnglish = english;
		BackColor = surfaceColor;
		Visible = moving || deleting;
		AccessibleName = Visible ? TitleText : string.Empty;
		AccessibleDescription = Visible ? $"{SubtitleText} {SelectionColorText}" : string.Empty;
		Invalidate();
	}

	public void SetSurfaceColor(Color surfaceColor, bool useNeoTheme)
	{
		neo = useNeoTheme;
		BackColor = surfaceColor;
		Invalidate();
	}

	public int MeasureContentWidth()
	{
		using Graphics graphics = CreateGraphics();
		using Font titleFont = CreateTextFont(title: true, neo ? 13f : 16f);
		using Font subtitleFont = CreateTextFont(title: false, neo ? 8.5f : 10.5f);
		int titleWidth = MeasureTextWidth(graphics, TitleText, titleFont);
		int subtitleWidth = MeasureTextWidth(graphics, SubtitleText, subtitleFont);
		int selectionColorWidth = MeasureTextWidth(graphics, SelectionColorText, subtitleFont);
		return TextLeft + Math.Max(titleWidth, Math.Max(subtitleWidth, selectionColorWidth)) + RightPadding + 3;
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		e.Graphics.Clear(BackColor);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		if (!Visible) return;

		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		RectangleF iconBounds = new(12f, 10f, 44f, Height - 20f);
		Color ink = neo ? (moveMode ? Color.Yellow : Color.FromArgb(255, 75, 88)) : Color.White;
		if (neo)
		{
			graphics.Clear(NeoTheme.Surface);
			NeoTheme.DrawFrame(graphics, ClientRectangle, ink);
			if (moveMode) NeoTheme.DrawText(graphics, "<+>", Rectangle.Round(iconBounds), 13, FontStyle.Bold, ink: ink);
			else DrawWarningIcon(graphics, iconBounds, ink);
		}
		else
		{
			RectangleF bodyBounds = new(2f, 2f, Width - 5f, Height - 5f);
			using GraphicsPath body = VisualDesign.RoundedRectangle(bodyBounds, 16f);
			Color fillColor = moveMode ? Color.FromArgb(22, 103, 74) : Color.FromArgb(132, 27, 44);
			Color outlineColor = moveMode ? Color.FromArgb(146, 239, 188) : Color.FromArgb(255, 215, 95);
			using SolidBrush fill = new(fillColor);
			using Pen outline = new(outlineColor, 2f);
			graphics.FillPath(fill, body);
			graphics.DrawPath(outline, body);

			if (moveMode) VisualDesign.DrawMoveIcon(graphics, iconBounds, Color.White);
			else DrawWarningIcon(graphics, iconBounds, Color.White);
		}

		int textWidth = Width - TextLeft - RightPadding;
		if (textWidth <= 0) return;
		Rectangle titleBounds = new(TextLeft, 9, textWidth, 32);
		Rectangle subtitleBounds = new(TextLeft, 43, textWidth, 25);
		Rectangle colorBounds = new(TextLeft, 67, textWidth, 25);
		using Font titleFont = FitFont(graphics, TitleText, title: true, neo ? 13f : 16f, neo ? 10f : 12.5f, textWidth);
		using Font subtitleFont = FitFont(graphics, SubtitleText, title: false, neo ? 8.5f : 10.5f, neo ? 7f : 8.5f, textWidth, SelectionColorText);
		TextFormatFlags drawFlags = TextFlags |
			(moveMode ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) |
			TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
		TextRenderer.DrawText(graphics, TitleText, titleFont, titleBounds, ink, drawFlags);
		Color detailInk = neo ? ink : Color.FromArgb(245, 248, 250);
		TextRenderer.DrawText(graphics, SubtitleText, subtitleFont, subtitleBounds, detailInk, drawFlags);
		TextRenderer.DrawText(graphics, SelectionColorText, subtitleFont, colorBounds, detailInk, drawFlags);
	}

	private static void DrawWarningIcon(Graphics graphics, RectangleF bounds, Color ink)
	{
		float centerX = bounds.Left + bounds.Width / 2f;
		float centerY = bounds.Top + bounds.Height / 2f;
		const float triangleRatio = .8660254f;
		float width = Math.Min(bounds.Width - 5f, (bounds.Height - 5f) / triangleRatio);
		float height = width * triangleRatio;
		float top = centerY - height / 2f;
		float bottom = centerY + height / 2f;
		using Pen outline = new(ink, 2.2f) { LineJoin = LineJoin.Round };
		graphics.DrawPolygon(outline, new[]
		{
			new PointF(centerX, top),
			new PointF(centerX + width / 2f, bottom),
			new PointF(centerX - width / 2f, bottom)
		});

		using Pen stem = new(ink, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
		graphics.DrawLine(stem, centerX, top + height * .38f, centerX, top + height * .61f);
		using SolidBrush dot = new(ink);
		graphics.FillEllipse(dot, centerX - 1.7f, top + height * .72f, 3.4f, 3.4f);
	}

	private Font CreateTextFont(bool title, float size) =>
		new(neo ? NeoTheme.FontName : "Segoe UI", size, title || !neo ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);

	private static int MeasureTextWidth(Graphics graphics, string text, Font font) =>
		TextRenderer.MeasureText(graphics, text, font, new Size(int.MaxValue, int.MaxValue), TextFlags).Width;

	private Font FitFont(Graphics graphics, string text, bool title, float startSize, float minSize, int maxWidth, string? extra = null)
	{
		for (float size = startSize; size >= minSize; size -= .5f)
		{
			Font candidate = CreateTextFont(title, size);
			if (MeasureTextWidth(graphics, text, candidate) <= maxWidth &&
				(extra == null || MeasureTextWidth(graphics, extra, candidate) <= maxWidth))
				return candidate;
			candidate.Dispose();
		}
		return CreateTextFont(title, minSize);
	}
}
