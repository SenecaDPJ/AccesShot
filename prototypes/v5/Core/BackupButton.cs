using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class BackupButton : Button
{
	private readonly Timer orbitTimer = new() { Interval = 32 };
	private long orbitStart;

	public BackupButton()
	{
		Cursor = Cursors.Hand;
		orbitTimer.Tick += (_, _) => Invalidate();
	}

	public void SetSaving(bool saving)
	{
		if (saving && AnimationPolicy.ContinuousEffects) { orbitStart = Environment.TickCount64; orbitTimer.Start(); }
		else orbitTimer.Stop();
		Invalidate();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing) orbitTimer.Dispose();
		base.Dispose(disposing);
	}

	private Color hoverInk;
	private bool hovered;
	private bool contrastSurface;
	private bool darkTheme;
	private bool neoTheme;

	public void SetHoverPalette(bool dark, bool neo, bool transparentSurface = false)
	{
		darkTheme = dark;
		neoTheme = neo;
		contrastSurface = transparentSurface;
		Color glow = neo ? (transparentSurface ? VisualDesign.ShootBorder(dark, true) : NeoTheme.Ink) : dark ? Color.White : Color.Black;
		hoverInk = neo ? (transparentSurface ? NeoTheme.HoverInk : NeoTheme.Surface) : dark ? Color.FromArgb(0, 156, 65) : Color.FromArgb(32, 145, 255);
		FlatAppearance.MouseOverBackColor = glow;
		FlatAppearance.MouseDownBackColor = glow;
		UpdateBorder();
		Invalidate();
	}

	private void UpdateBorder() => FlatAppearance.BorderColor = hovered && !neoTheme ? hoverInk : ForeColor;

	protected override void OnMouseEnter(EventArgs e)
	{
		base.OnMouseEnter(e);
		hovered = true;
		UpdateBorder();
		Invalidate();
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		hovered = false;
		UpdateBorder();
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		int size = Math.Min(ClientSize.Width, ClientSize.Height) - 7;
		if (size < 10) return;

		Graphics graphics = e.Graphics;
		if (contrastSurface)
		{
			Rectangle bounds = new(1, 1, ClientSize.Width - 3, ClientSize.Height - 3);
			using GraphicsPath surface = VisualDesign.RoundedRectangle(bounds, 5f);
			using SolidBrush fill = new(!neoTheme && hovered ? FlatAppearance.MouseOverBackColor : darkTheme && !neoTheme ? VisualDesign.ToolbarFill(true) : VisualDesign.ShootSurface(darkTheme, neoTheme));
			using Pen border = new(neoTheme ? (hovered ? NeoTheme.HoverInk : VisualDesign.ShootBorder(darkTheme, true)) : hovered ? hoverInk : darkTheme ? ForeColor : VisualDesign.ShootBorder(false, false), 1f);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.FillPath(fill, surface);
			graphics.DrawPath(border, surface);
		}
		if (orbitTimer.Enabled && AnimationPolicy.ContinuousEffects)
		{
			var orbitState = graphics.Save();
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TranslateTransform(ClientSize.Width / 2f, ClientSize.Height / 2f);
			float scale = (size + 2) / 96f;
			graphics.ScaleTransform(scale, scale);
			CreationIcon.DrawOrbit(graphics, neoTheme || darkTheme ? Color.FromArgb(0, 172, 76) : Color.FromArgb(32, 145, 255), Environment.TickCount64 - orbitStart);
			graphics.Restore(orbitState);
			size = (int)(size * .67f);
		}
		GraphicsState state = graphics.Save();
		try
		{
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.TranslateTransform((ClientSize.Width - size) / 2f, (ClientSize.Height - size) / 2f);
			graphics.ScaleTransform(size / 20f, size / 20f);
			using Pen ink = new(hovered ? hoverInk : ForeColor, 1.5f) { LineJoin = LineJoin.Round };
			graphics.DrawPolygon(ink, new[]
			{
				new Point(1, 1), new Point(15, 1), new Point(19, 5),
				new Point(19, 19), new Point(1, 19)
			});
			graphics.DrawLines(ink, new[] { new Point(5, 1), new Point(5, 8), new Point(14, 8), new Point(14, 1) });
			graphics.DrawLine(ink, 11, 3, 11, 6);
			graphics.DrawLines(ink, new[] { new Point(4, 19), new Point(4, 11), new Point(16, 11), new Point(16, 19) });
			graphics.DrawLine(ink, 7, 14, 13, 14);
		}
		finally
		{
			graphics.Restore(state);
		}
	}
}
