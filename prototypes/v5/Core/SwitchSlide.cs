using System;
using System.Windows.Forms;

namespace AccessShot;

internal sealed class SwitchSlide : IDisposable
{
	private readonly Timer timer = new() { Interval = AnimationPolicy.FrameInterval(15) };
	private readonly bool binary;
	private readonly bool capsule;
	private double from;
	private double target;
	private int duration;
	private long? started;

	public bool Moving => timer.Enabled;

	public SwitchSlide(Action invalidate, double initialPosition, bool binary = false, bool capsule = false)
	{
		this.binary = binary;
		this.capsule = capsule;
		target = initialPosition;
		timer.Tick += (_, _) =>
		{
			// Begin on the UI thread once the new theme or SHOOT surfaces have been applied.
			started ??= Environment.TickCount64;
			if (Environment.TickCount64 - started.Value >= duration) timer.Stop();
			invalidate();
		};
	}

	public double Position
	{
		get
		{
			if (!Moving) return target;
			if (started is not long start) return from;
			double t = Math.Clamp((Environment.TickCount64 - start) / (double)duration, 0, 1);
			double eased = binary ? t * t * t * (t * (6 * t - 15) + 10) : t * t * (3 - 2 * t);
			return from + (target - from) * eased;
		}
	}

	public void SetPosition(double next, bool animate)
	{
		animate = animate && AnimationPolicy.Enabled;
		if (animate && next == target) return;
		from = Position;
		target = next;
		timer.Stop();
		double distance = Math.Abs(target - from);
		if (!animate || distance < .001) return;
		int fullDuration = capsule ? (int)(225 + 135 * distance) : Math.Max(110, (int)Math.Round((binary ? 240 : 340) * distance));
		duration = AnimationPolicy.TransitionDuration(fullDuration);
		started = null;
		timer.Start();
	}

	public void Dispose() => timer.Dispose();
}
