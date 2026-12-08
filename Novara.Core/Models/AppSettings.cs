using System.Text.Json.Serialization;

namespace Novara.Models;

public class AppSettings
{



    public string Theme { get; set; } = "类纸 · 淡杏";




    public bool AnimationsEnabled { get; set; } = true;





    public bool HoverLiftEnabled { get; set; } = true;



    public string UpdatePendingVersion { get; set; } = "";




    public bool AutoCheckUpdates { get; set; }


    public DateTime? LastCheckUtc { get; set; }
    public bool AutoStart { get; set; }
    public bool ContextMenu { get; set; } = true;
    public string CloseBehavior { get; set; } = "直接退出";
    public List<string> VisibleTabs { get; set; } = new() { "备忘", "文件", "计划", "日记" };




    public bool UsageCardEnabled { get; set; } = true;
    public bool PrivacyLockEnabled { get; set; }

    public int AutoLockSeconds { get; set; }
    public bool AutoLockOnSystemLock { get; set; }

    public bool QuickCaptureEnabled { get; set; } = false;
    public string QuickCaptureHotkey { get; set; } = "CtrlShiftN";
    public bool GcmMigrationRejected { get; set; }
    public bool KdfMigrationRejected { get; set; }
    public bool V5MigrationRejected { get; set; }
    public string AppLanguage { get; set; } = "";
    public bool HasCompletedWelcome { get; set; }
    public bool HasCompletedCarousel { get; set; }
    public bool SpaceGuideSeen { get; set; }
    public bool WelcomeOnLaunch { get; set; } = true;

    public string EdgeMenuSide { get; set; } = "左侧";

    public bool BackupEnabled { get; set; }
    public bool AutoBackupEnabled { get; set; }
    public int BackupFreq { get; set; }


    public bool StatsEnabled { get; set; } = true;

    public bool McpEnabled { get; set; }
    public string McpToken { get; set; } = "";
    public List<string> McpAllowedProcesses { get; set; } = new();
    public bool McpDeleteEnabled { get; set; }
    public bool McpDetailExpanded { get; set; } = true;


    public List<McpClientPermRecord> McpClientPermissions { get; set; } = new();
    public bool McpPermMigrated { get; set; }

    public List<WorkspaceItem> Workspaces { get; set; } = new();


    public bool SyncDetailExpanded { get; set; } = true;




    public string MemoCardDisplayMode { get; set; } = "auto";




    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? UngroupedCardExpanded { get; set; }




    public int PathPropertyRefreshMinutes { get; set; }
}


public sealed class McpClientPermRecord
{
    public string Path { get; set; } = "";
    public long Permissions { get; set; }
}
