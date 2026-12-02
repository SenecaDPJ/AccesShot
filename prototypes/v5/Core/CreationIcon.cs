using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace AccessShot;

internal static class CreationIcon
{
	public static void Draw(Graphics g, Rectangle bounds, string title, bool highlighted, long? elapsed,
		float colorPulse = 0, Color? pulseTarget = null)
	{
		float diameter = Math.Min(bounds.Width, bounds.Height) * .77f;
		if (diameter < 4) return;
		var state = g.Save();
		try
		{
			g.TranslateTransform(bounds.Left + bounds.Width / 2f, bounds.Top + bounds.Height / 2f);
			g.ScaleTransform(diameter / 80, diameter / 80);
			RectangleF bezel = new(-39, -39, 78, 78);
			RectangleF face = new(-35, -35, 70, 70);
			Color enamel = PulseAccent(title);
			if (AnimationPolicy.LowCost && pulseTarget is Color target && colorPulse > 0)
				enamel = MixColor(enamel, target, colorPulse);
			if (elapsed is long ms && AnimationPolicy.ContinuousEffects) DrawOrbit(g, enamel, ms);
			using LinearGradientBrush metal = new(bezel, Color.White, Color.Black, 65f);
			metal.InterpolationColors = new ColorBlend { Positions = new[] { 0f, .33f, .58f, 1f },
				Colors = new[] { Color.White, Color.FromArgb(190, 211, 222), Color.FromArgb(78, 106, 124), Color.FromArgb(190, 210, 222) } };
			g.FillEllipse(metal, bezel);
			using Pen edge = new(Color.FromArgb(59, 87, 102), 1f);
			g.DrawEllipse(edge, bezel);
			using LinearGradientBrush glaze = new(face, Color.White, Color.Black, 65f);
			glaze.InterpolationColors = new ColorBlend { Positions = new[] { 0f, .43f, 1f },
				Colors = new[] { ControlLight(enamel), highlighted ? ControlLight(enamel) : enamel, System.Windows.Forms.ControlPaint.Dark(enamel, .48f) } };
			g.FillEllipse(glaze, face);
			g.DrawEllipse(edge, face);
			using Pen glint = new(Color.FromArgb(133, Color.White), 1.2f);
			g.DrawArc(glint, -32, -32, 64, 64, 197, 85);
			using Pen stroke = new(Color.White, 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
			if (title == "APLICACIÓN")
			{
				using var window = VisualDesign.RoundedRectangle(new RectangleF(-21,-16,40,31),4);
				g.DrawPath(stroke,window);
				g.DrawLine(stroke,-20,-7,18,-7);
				g.FillEllipse(Brushes.White,-16,-13,3,3);
				g.FillEllipse(Brushes.White,-11,-13,3,3);
				g.FillEllipse(metal,5,3,21,21);
				using SolidBrush badge = new(Color.FromArgb(147,58,9));
				g.FillEllipse(badge,7,5,17,17);
				g.DrawLine(stroke,11,13.5f,20,13.5f);
				g.DrawLine(stroke,15.5f,9,15.5f,18);
			}
			else if (title == "URL")
			{
				g.RotateTransform(-40);
				using var first = VisualDesign.RoundedRectangle(new RectangleF(-24,-9,23,18),9);
				using var second = VisualDesign.RoundedRectangle(new RectangleF(1,-9,23,18),9);
				g.DrawPath(stroke,first);
				g.DrawPath(stroke,second);
				using Pen recess = new(enamel,8) { StartCap = LineCap.Round, EndCap = LineCap.Round };
				g.DrawLine(recess,-8,0,8,0);
				g.DrawLine(stroke,-9,0,9,0);
			}
			else
			{
				g.RotateTransform(-28);
				g.DrawPolygon(stroke,new Point[] { new(-23,0),new(-11,-14),new(20,-14),new(20,14),new(-11,14) });
				g.DrawEllipse(stroke,-14,-2,4,4);
				g.DrawLine(stroke,-2,-5,12,-5);
				g.DrawLine(stroke,5,-5,5,7);
			}
		}
		finally { g.Restore(state); }
	}

	internal static void DrawOrbit(Graphics g, Color enamel, long ms)
	{
		const int period = 1440;
		Color light = ControlLight(enamel);
		for (int dot = 5; dot >= 0; dot--)
		{
			double phase = ((ms - dot * 42) % period) * (2 * Math.PI / period);
			double angle = phase - .32 * Math.Sin(phase) - Math.PI / 2;
			float x = 45 * (float)Math.Cos(angle);
			float y = 45 * (float)Math.Sin(angle);
			float r = 2.9f - dot * .28f;
			using SolidBrush paint = new(Color.FromArgb(255 - dot * 30, light));
			g.FillEllipse(paint, x - r, y - r, 2 * r, 2 * r);
			if (dot == 0)
			{
				using Pen rim = new(enamel, .9f);
				g.DrawEllipse(rim, x - r, y - r, 2 * r, 2 * r);
			}
		}
	}

	internal static Color PulseAccent(string title) => title switch
	{
		"APLICACIÓN" => Color.FromArgb(208, 100, 22),
		"URL" => Color.FromArgb(7, 129, 137),
		_ => Color.FromArgb(147, 83, 137)
	};

	private static Color MixColor(Color a, Color b, double amount) => Color.FromArgb(
		(int)Math.Round(a.R + (b.R - a.R) * amount),
		(int)Math.Round(a.G + (b.G - a.G) * amount),
		(int)Math.Round(a.B + (b.B - a.B) * amount));

	private static Color ControlLight(Color color) => System.Windows.Forms.ControlPaint.Light(color, .55f);
}
