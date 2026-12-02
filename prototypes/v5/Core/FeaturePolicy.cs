namespace AccessShot;

internal enum AccessShotFeature
{
	CreateEntries,
	OpenEntries,
	EditEntries,
	MoveEntries,
	ResizeEntries,
	DeleteEntries,
	BackupAndRestore,
	Language,
	LightDarkThemes,
	Undo,
	ToolbarPosition,
	ToolbarFolding,
	ExtendedDesktop,
	AdvancedDisplayPreferences,
	ShootMode,
	NeoMode,
	NeoPalette,
	CloneEntries,
	Layers,
	Rotation,
	BasicColorCustomization,
	AppearanceCustomization,
	FontSizeCustomization,
	BrowserProfileManagement
}

/// <summary>
/// Build-time feature contract. It is deliberately independent of user
/// configuration so editing a JSON file cannot grant a different edition.
/// </summary>
internal static class FeaturePolicy
{
	// The edition is selected at build time. There is no entitlement, token,
	// account, or in-app upgrade path that can change these capabilities.
	public static string EditionName
	{
		get
		{
#if ACCESS_SHOT_GITHUB
			return GitHubFreemiumLicense.IsUnlocked ? "FREEMIUM" : "FREE";
#elif ACCESS_SHOT_FREE
			return "FREE";
#elif ACCESS_SHOT_FREEMIUM
			return "FREEMIUM";
#else
			return "PRO";
#endif
		}
	}

	public static string UpgradeMessageSpanishFor(AccessShotFeature feature)
	{
		if (Allows(feature)) return string.Empty;
#if ACCESS_SHOT_GITHUB
		if (IsGitHubFreemiumFeature(feature)) return "Completa la acción para obtener FREEMIUM";
		return "PRO solo está disponible en Microsoft Store";
#elif ACCESS_SHOT_FREE
		if (feature is AccessShotFeature.NeoMode
			or AccessShotFeature.ExtendedDesktop
			or AccessShotFeature.BasicColorCustomization)
			return "Completa la acción para obtener FREEMIUM";
		return "Compra PRO para disfrutar todas las funcionalidades";
#elif ACCESS_SHOT_FREEMIUM
		return "Compra PRO para disfrutar todas las funcionalidades";
#else
		return string.Empty;
#endif
	}

	public static bool IsFreemium
	{
		get
		{
#if ACCESS_SHOT_GITHUB
			return GitHubFreemiumLicense.IsUnlocked;
#elif ACCESS_SHOT_FREEMIUM
			return true;
#else
			return false;
#endif
		}
	}

	public static bool IsGitHubFreemiumFeature(AccessShotFeature feature)
		=> feature is AccessShotFeature.NeoMode
			or AccessShotFeature.ExtendedDesktop
			or AccessShotFeature.BasicColorCustomization;

	public static bool Allows(AccessShotFeature feature)
	{
#if ACCESS_SHOT_GITHUB
		bool common = feature is AccessShotFeature.CreateEntries
			or AccessShotFeature.OpenEntries
			or AccessShotFeature.EditEntries
			or AccessShotFeature.MoveEntries
			or AccessShotFeature.ResizeEntries
			or AccessShotFeature.DeleteEntries
			or AccessShotFeature.BackupAndRestore
			or AccessShotFeature.Language
			or AccessShotFeature.LightDarkThemes
			or AccessShotFeature.Undo;
		if (common) return true;
		return IsGitHubFreemiumFeature(feature) && GitHubFreemiumLicense.IsUnlocked;
#elif ACCESS_SHOT_FREE || ACCESS_SHOT_FREEMIUM
		bool common = feature is AccessShotFeature.CreateEntries
			or AccessShotFeature.OpenEntries
			or AccessShotFeature.EditEntries
			or AccessShotFeature.MoveEntries
			or AccessShotFeature.ResizeEntries
			or AccessShotFeature.DeleteEntries
			or AccessShotFeature.BackupAndRestore
			or AccessShotFeature.Language
			or AccessShotFeature.LightDarkThemes
			or AccessShotFeature.Undo;
		if (common) return true;
#if ACCESS_SHOT_FREEMIUM
		return feature is AccessShotFeature.NeoMode
			or AccessShotFeature.ExtendedDesktop
			or AccessShotFeature.BasicColorCustomization;
#else
		return false;
#endif
#else
		return true;
#endif
	}
}
