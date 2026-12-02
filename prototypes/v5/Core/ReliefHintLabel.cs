using System;
using System.Drawing;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class ReliefHintLabel : Label
{
	public bool Neo { get; set; }
	public bool ContrastSurface { get; set; }
	public bool DarkTheme { get; set; } = true;

	public void SetVisualMode(bool dark, bool neo, bool contrastSurface)
	{
		DarkTheme = dark;
		Neo = neo;
		ContrastSurface = contrastSurface;
		Invalidate();
	}
	private bool hovered;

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

	protected override void OnPaint(PaintEventArgs e)
	{
		bool highlighted = hovered || (Focused && ShowFocusCues);
		Color accent = Neo ? NeoTheme.Ink : DarkTheme ? Color.FromArgb(94, 223, 164) : Color.FromArgb(16, 87, 147);
		Color hot = Neo ? NeoTheme.HoverInk : accent;
		Color face = highlighted ? hot : DarkTheme || Neo ? Color.Black : Color.White;
		Color text = highlighted ? (DarkTheme || Neo ? Color.Black : Color.White) : accent;
		var bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
		if (bounds.Width < 4 || bounds.Height < 4) return;
		using var shape = VisualDesign.RoundedRectangle(bounds, Neo ? 3f : bounds.Height / 2f);
		using var fill = new SolidBrush(face);
		using var border = new Pen(highlighted ? hot : accent, highlighted ? 2f : 1.4f);
		e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
		e.Graphics.FillPath(fill, shape);
		e.Graphics.DrawPath(border, shape);
		TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, text,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
	}
}