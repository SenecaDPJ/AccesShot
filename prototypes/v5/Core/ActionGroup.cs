using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class ActionGroup : Panel
{
	private string caption;
	private bool dark = true;
	private bool neo;
	private bool transparentSurface;
	public const int ButtonMarginWidth = 6;
	public const int CaptionHeight = 26;
	public const int ButtonRowHeight = 156;

	public FlowLayoutPanel Buttons { get; }
	public string SpanishCaption { get; }
	public string Caption
	{
		get => caption;
		set { caption = value; AccessibleName = value; Invalidate(); }
	}

	public ActionGroup(string title, int buttonCount)
	{
		int width = buttonCount * (112 + ButtonMarginWidth);
		Size = new Size(width, CaptionHeight + ButtonRowHeight);
		Margin = new Padding(0, 0, 22, 0);
		BackColor = VisualDesign.ToolbarFill(dark);
		SpanishCaption = title;
		caption = title;
		AccessibleName = title;
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

		Buttons = new FlowLayoutPanel
		{
			Location = new Point(0, CaptionHeight),
			Size = new Size(width, ButtonRowHeight),
			FlowDirection = FlowDirection.LeftToRight,
			WrapContents = false,
			AutoSize = false,
			Padding = Padding.Empty,
			Margin = Padding.Empty,
			BackColor = VisualDesign.ToolbarFill(dark)
		};
		Controls.Add(Buttons);
	}

	public void SetButtonWidth(int buttonWidth)
	{
		int width = Buttons.Controls.OfType<ActionTile>().Count() * (buttonWidth + ButtonMarginWidth)
			+ Buttons.Controls.OfType<Button>().Sum(b => b.Width + b.Margin.Horizontal);
		if (Width == width) return;
		Buttons.SuspendLayout();
		foreach (ActionTile button in Buttons.Controls.OfType<ActionTile>()) button.Width = buttonWidth;
		Width = Buttons.Width = width;
		Buttons.ResumeLayout();
	}

	public void SetTheme(bool useDarkTheme, bool useNeoTheme, bool transparentSurface = false)
	{
		dark = useDarkTheme;
		neo = useNeoTheme;
		this.transparentSurface = transparentSurface;
		BackColor = transparentSurface ? VisualDesign.DesktopKey : neo ? NeoTheme.Surface : VisualDesign.ToolbarFill(dark);
		Buttons.BackColor = BackColor;
		foreach (ActionTile button in Buttons.Controls.OfType<ActionTile>()) button.SetTheme(dark, neo, transparentSurface);
		Invalidate(true);
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		e.Graphics.Clear(BackColor);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		if (neo)
		{
			Rectangle captionBounds = new(0, 1, Width, 22);
			if (transparentSurface)
			{
				Size measured = TextRenderer.MeasureText(e.Graphics, caption, Font, new Size(Width, 22), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
				int width = Math.Min(Width - 8, measured.Width + 18);
				Rectangle surfaceBounds = new((Width - width) / 2, 1, width, 22);
				using GraphicsPath surfaceShape = VisualDesign.RoundedRectangle(surfaceBounds, 11f);
				using SolidBrush surfaceFill = new(NeoTheme.Surface);
				using Pen surfaceBorder = new(NeoTheme.Ink, 1f);
				e.Graphics.FillPath(surfaceFill, surfaceShape);
				e.Graphics.DrawPath(surfaceBorder, surfaceShape);
			}
			NeoTheme.DrawText(e.Graphics, $"[ {caption} ]", captionBounds, 9, FontStyle.Bold);
			return;
		}
		if (transparentSurface)
		{
			Rectangle captionBounds = new(0, 1, Width, 22);
			using Font font = new("Segoe UI", 8.25f, FontStyle.Bold, GraphicsUnit.Point);
			Size measured = TextRenderer.MeasureText(e.Graphics, caption, font, new Size(Width, 22), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
			int width = Math.Min(Width - 8, measured.Width + 18);
			Rectangle surfaceBounds = new((Width - width) / 2, 1, width, 22);
			using GraphicsPath surfaceShape = VisualDesign.RoundedRectangle(surfaceBounds, 11f);
			using SolidBrush surfaceFill = new(VisualDesign.ShootSurface(dark, neo: false));
			using Pen surfaceBorder = new(VisualDesign.ShootBorder(dark, neo: false), 1f);
			e.Graphics.FillPath(surfaceFill, surfaceShape);
			e.Graphics.DrawPath(surfaceBorder, surfaceShape);
			TextRenderer.DrawText(e.Graphics, caption, font, captionBounds, VisualDesign.ThemeText(dark),
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
			return;
		}
		VisualDesign.DrawGroupCaption(e.Graphics, new Rectangle(0, 0, Width, 24), caption, dark);
	}
}
