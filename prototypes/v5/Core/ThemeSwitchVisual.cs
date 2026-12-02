using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;


namespace AccessShot;

internal sealed class ThemeSwitchVisual : IDisposable
{
	internal const float NeoStrokeWidth = 1.4f;
	private readonly Bitmap darkTrack = ActionTile.LoadIllustration("theme-track-dark");
	private readonly Bitmap lightTrack = ActionTile.LoadIllustration("theme-track-light");
	private readonly Bitmap moonKnob = ActionTile.LoadIllustration("theme-knob-moon");
	private readonly Bitmap sunKnob = ActionTile.LoadIllustration("theme-knob-sun");
	private readonly SwitchSlide slide;

	public ThemeSwitchVisual(Action invalidate) => slide = new SwitchSlide(invalidate, 0, binary: true);

	public void SetLight(bool light, bool animate) => slide.SetPosition(light ? 1 : 0, animate);

	public void Draw(Graphics graphics, Rectangle bounds, bool neo, Color ink)
	{
		if (bounds.Width < 24 || bounds.Height < 24) return;
		float light = (float)slide.Position;
		Rectangle track = GetTrackBounds(bounds);
		Rectangle thumb = GetKnobBounds(track, 1 - light);

		if (neo)
		{
			using GraphicsPath capsule = VisualDesign.RoundedRectangle(track, track.Width / 2f);
			using Pen stroke = new(ink, NeoStrokeWidth);
			graphics.DrawPath(stroke, capsule);
			graphics.DrawEllipse(stroke, thumb);
			string glyph = light >= .5f ? "☼" : "☾";
			NeoTheme.DrawText(graphics, glyph, thumb, 13, FontStyle.Bold, ink: ink);
			return;
		}

		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
		DrawBlend(graphics, darkTrack, lightTrack, track, light);
		int level = (int)Math.Round(light * 255);
		FillWell(graphics, track, Color.FromArgb(level, level, level));
		if (slide.Moving)
		{
			int opacity = (int)Math.Round(57 * Math.Sin(Math.PI * light));
			using SolidBrush reflection = new(Color.FromArgb(opacity, 164, 221, 255));
			graphics.FillEllipse(reflection, Rectangle.Inflate(thumb, 2, 2));
		}
		DrawBlend(graphics, moonKnob, sunKnob, thumb, light);
	}

	internal static void FillWell(Graphics graphics, Rectangle track, Color color)
	{
		int inset = Math.Max(2, (int)Math.Round(track.Width * .12));
		Rectangle well = Rectangle.Inflate(track, -inset, -inset);
		using var path = VisualDesign.RoundedRectangle(well, well.Width / 2f);
		using var brush = new SolidBrush(color);
		graphics.FillPath(brush, path);
	}

	internal static Rectangle GetTrackBounds(Rectangle bounds)
	{
		int height = bounds.Height - 2;
		int width = Math.Min(bounds.Width - 4, (int)Math.Round(height * .52));
		return new Rectangle(
			bounds.Left + (bounds.Width - width) / 2,
			bounds.Top + (bounds.Height - height) / 2,
			width,
			height);
	}

	internal static Rectangle GetKnobBounds(Rectangle track, double position)
	{
		int inset = Math.Max(3, (int)Math.Round(track.Width * .11));
		int diameter = track.Width - inset * 2;
		int travel = track.Height - inset * 2 - diameter;
		int thumbTop = track.Top + inset + (int)Math.Round(travel * position);
		return new(track.Left + inset, thumbTop, diameter, diameter);
	}

	internal static void DrawBlend(Graphics graphics, Bitmap dark, Bitmap light, Rectangle bounds, float amount)
	{
		if (amount >= .998f) { graphics.DrawImage(light, bounds); return; }
		graphics.DrawImage(dark, bounds);
		if (amount <= .002f) return;
		using ImageAttributes attributes = new();
		attributes.SetWrapMode(WrapMode.TileFlipXY);
		attributes.SetColorMatrix(new ColorMatrix { Matrix33 = amount });
		graphics.DrawImage(light, bounds, 0, 0, light.Width, light.Height, GraphicsUnit.Pixel, attributes);
	}

	public void Dispose()
	{
		slide.Dispose();
		darkTrack.Dispose();
		lightTrack.Dispose();
		moonKnob.Dispose();
		sunKnob.Dispose();
	}
}
