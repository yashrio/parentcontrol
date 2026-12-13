namespace parentcontrol.Services;

/// <summary>
/// 网页可以下发的“带类型”指令（配置指令里带 type 属性的那些）。
/// 新增这类指令时必须登记在这里：没有登记的类型会被直接拒绝，不会落到“应用配置”那一步。
/// </summary>
public static class TypedCommands
{
    public static readonly string[] Known =
    {
        "resetLockState",
        "checkUpdate",
        "changePassword",
        "startScreenView",
        "stopScreenView",
        "activateScenario",
        "addScenario",
        "updateScenario",
        "deleteScenario"
    };

    public static bool IsKnown(string? configType) =>
        configType is not null && Array.Exists(Known, known => string.Equals(known, configType, StringComparison.Ordinal));
}
