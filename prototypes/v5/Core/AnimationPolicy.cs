using System;

namespace AccessShot;

internal enum AnimationTier
{
	None,
	LowCost,
	Full
}

/// <summary>
/// Edition-level animation profile. FREE has no animated transitions or
/// periodic visual effects; FREEMIUM keeps only brief, low-frequency feedback.
/// </summary>
internal static class AnimationPolicy
{
#if ACCESS_SHOT_GITHUB
	public static AnimationTier Tier => GitHubFreemiumLicense.IsUnlocked ? AnimationTier.LowCost : AnimationTier.None;
#elif ACCESS_SHOT_FREE
	public const AnimationTier Tier = AnimationTier.None;
#elif ACCESS_SHOT_FREEMIUM
	public const AnimationTier Tier = AnimationTier.LowCost;
#else
	public const AnimationTier Tier = AnimationTier.Full;
#endif

	public static bool Enabled => Tier != AnimationTier.None;
	public static bool LowCost => Tier == AnimationTier.LowCost;
	public static bool ContinuousEffects => Tier == AnimationTier.Full;

	public static int FrameInterval(int fullIntervalMs) => LowCost ? Math.Max(fullIntervalMs, 80) : fullIntervalMs;
	public static int PulseFrameInterval(int fullIntervalMs) => LowCost ? Math.Max(fullIntervalMs, 160) : fullIntervalMs;
	public static int PulsePeriodMs => LowCost ? 1500 : 1100;

	public static int TransitionDuration(int fullDurationMs) => LowCost ? Math.Min(fullDurationMs, 240) : fullDurationMs;

	public static int HelpFadeDurationMs => LowCost ? 240 : 460;
}
