# 计划：应用使用记录功能

## 背景

当前系统只记录总的电脑使用时间，不区分具体使用了哪些应用程序。用户希望增加应用级别的使用统计，包括：
- 记录每日使用了哪些应用程序（排除系统应用）
- 记录每个应用的使用时间段
- 统计每个应用的使用时长
- 在 parentcontrol 和 uniapp 端查看这些数据

## 目标

实现应用使用跟踪功能，能够：
1. 检测当前活跃的前台应用程序
2. 记录每个应用的使用时间段和时长
3. 排除系统应用（如 explorer.exe, svchost.exe 等）
4. 数据持久化到每日统计文件
5. 通过 WebSocket 上报到云端
6. 在 uniapp 端查看应用使用统计

## 技术方案

### 1. 数据模型设计

#### 1.1 应用使用记录项 (AppUsageItem)
**文件**: `parentcontrol/Models/AppUsageItem.cs` (新增)

```csharp
public class AppUsageItem
{
    /// <summary>应用名称（从窗口标题或进程名获取）</summary>
    public string AppName { get; set; } = string.Empty;

    /// <summary>进程名称</summary>
    public string ProcessName { get; set; } = string.Empty;

    /// <summary>可执行文件路径</summary>
    public string? ExecutablePath { get; set; }

    /// <summary>首次启动时间</summary>
    public DateTime FirstStartTime { get; set; }

    /// <summary>最后活跃时间</summary>
    public DateTime LastActiveTime { get; set; }

    /// <summary>累计使用时长（秒）</summary>
    public int TotalSeconds { get; set; }

    /// <summary>使用时间段列表（开始时间-结束时间）</summary>
    public List<AppUsageSession> Sessions { get; set; } = new();

    /// <summary>当前是否活跃</summary>
    public bool IsActive { get; set; }

    /// <summary>格式化显示时长</summary>
    public string FormattedUsage => ...
}

public class AppUsageSession
{
    /// <summary>开始时间</summary>
    public DateTime StartTime { get; set; }

    /// <summary>结束时间（如果仍在使用则为 null）</summary>
    public DateTime? EndTime { get; set; }

    /// <summary>时长（秒）</summary>
    public int DurationSeconds => ...
}
```

#### 1.2 扩展每日使用记录
**文件**: `parentcontrol/Models/DailyUsageRecord.cs`

在现有类中添加：
```csharp
/// <summary>应用使用记录列表</summary>
public List<AppUsageItem> AppUsages { get; set; } = new();

/// <summary>获取指定应用的使用记录</summary>
public AppUsageItem? GetAppUsage(string processName) => ...

/// <summary>获取今日使用最多的应用</summary>
public List<AppUsageItem> GetTopApps(int count = 5) => ...
```

#### 1.3 扩展设备状态协议
**文件**: `ParentControl.Shared.Protocol/Protocol/DeviceStatus.cs`

在 `DeviceStatus` 类中添加：
```csharp
/// <summary>应用使用统计（上报时使用）</summary>
public List<AppUsageInfo>? AppUsages { get; set; }
```

新增简洁的应用信息类用于传输：
```csharp
public class AppUsageInfo
{
    public string AppName { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public int TotalSeconds { get; set; }
    public bool IsActive { get; set; }
}
```

#### 1.4 TypeScript 类型定义
**文件**: `ParentControl.Web.UniApp/src/types/index.ts`

```typescript
export interface AppUsageInfo {
  appName: string
  processName: string
  totalSeconds: number
  isActive: boolean
}

export interface AppUsageSession {
  startTime: string
  endTime: string | null
  durationSeconds: number
}

export interface AppUsageDetail extends AppUsageInfo {
  firstStartTime: string
  lastActiveTime: string
  sessions: AppUsageSession[]
}

// 扩展 DeviceStatus
export interface DeviceStatus {
  // ... 现有字段 ...
  appUsages?: AppUsageInfo[]
}
```

### 2. 应用跟踪服务

#### 2.1 创建 AppTracker 服务
**文件**: `parentcontrol/Services/AppTrackerService.cs` (新增)

使用 Win32 API 获取当前活跃窗口：
```csharp
public class AppTrackerService : IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly System.Windows.Forms.Timer _trackTimer;
    private string? _lastProcessName;
    private DateTime _lastActiveTime;
    private readonly HashSet<string> _systemProcesses; // 系统进程黑名单

    // Win32 API 声明
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    public AppTrackerService(SettingsService settingsService)
    {
        _settingsService = settingsService;
        _trackTimer = new System.Windows.Forms.Timer { Interval = 1000 }; // 每秒检查一次
        _trackTimer.Tick += OnTrackTick;

        // 初始化系统进程黑名单
        _systemProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "svchost", "csrss", "winlogon", "services",
            "lsass", "smss", "System", "Registry", "Memory Compression",
            "SearchIndexer", "dwm", "fontdrvhost", "WmiPrvSE",
            "spoolsv", "taskhostw", "sihost", "ctfmon", "RuntimeBroker"
        };
    }

    public void Start() => _trackTimer.Start();
    public void Stop() => _trackTimer.Stop();

    private void OnTrackTick(object? sender, EventArgs e)
    {
        // 获取当前活跃窗口的进程信息
        var appInfo = GetCurrentActiveApp();
        if (appInfo == null || IsSystemProcess(appInfo.ProcessName)) return;

        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var usage = _settingsService.Usage;

        // 检查日期变化
        if (usage.Date != today)
        {
            _settingsService.LoadUsage();
            usage = _settingsService.Usage;
        }

        // 查找或创建应用记录
        var appUsage = usage.AppUsages.FirstOrDefault(a =>
            a.ProcessName.Equals(appInfo.ProcessName, StringComparison.OrdinalIgnoreCase));

        if (appUsage == null)
        {
            appUsage = new AppUsageItem
            {
                AppName = appInfo.AppName,
                ProcessName = appInfo.ProcessName,
                ExecutablePath = appInfo.ExecutablePath,
                FirstStartTime = now,
                LastActiveTime = now,
                IsActive = true
            };
            usage.AppUsages.Add(appUsage);
        }

        // 更新活跃状态
        if (_lastProcessName != null && _lastProcessName != appInfo.ProcessName)
        {
            // 上一个应用失去焦点，结束其会话
            EndLastAppSession();
        }

        // 更新当前应用
        appUsage.LastActiveTime = now;
        appUsage.IsActive = true;

        // 更新当前会话
        var currentSession = appUsage.Sessions.LastOrDefault(s => s.EndTime == null);
        if (currentSession == null)
        {
            currentSession = new AppUsageSession { StartTime = now };
            appUsage.Sessions.Add(currentSession);
        }

        // 计算时长增量
        var elapsed = (int)(now - _lastActiveTime).TotalSeconds;
        if (elapsed > 0 && elapsed < 60) // 防止异常值
        {
            appUsage.TotalSeconds += elapsed;
        }

        _lastProcessName = appInfo.ProcessName;
        _lastActiveTime = now;

        // 保存到文件（每分钟保存一次或应用切换时）
        MaybeSaveUsage();
    }

    private AppInfo? GetCurrentActiveApp()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;

        GetWindowThreadProcessId(hwnd, out uint processId);

        try
        {
            using var process = Process.GetProcessById((int)processId);
            var appName = new StringBuilder(256);
            GetWindowText(hwnd, appName, appName.Capacity);

            return new AppInfo
            {
                AppName = appName.ToString(),
                ProcessName = process.ProcessName,
                ExecutablePath = GetProcessPath(process)
            };
        }
        catch { return null; }
    }

    private bool IsSystemProcess(string processName) =>
        _systemProcesses.Contains(processName);
}
```

### 3. 集成到现有系统

#### 3.1 MonitorService 集成
**文件**: `parentcontrol/Services/MonitorService.cs`

在构造函数中注入 AppTrackerService：
```csharp
private readonly AppTrackerService _appTracker;

public MonitorService(SettingsService settingsService, AppTrackerService appTracker)
{
    _settingsService = settingsService;
    _appTracker = appTracker;
    // ... 其他初始化 ...
}

public void Start()
{
    // ... 现有代码 ...
    _appTracker.Start();
}

public void Stop()
{
    // ... 现有代码 ...
    _appTracker.Stop();
}
```

#### 3.2 RemoteControlService 状态上报
**文件**: `parentcontrol/Services/RemoteControlService.cs`

修改 `CreateDeviceStatus` 方法：
```csharp
private DeviceStatus CreateDeviceStatus()
{
    var status = new DeviceStatus
    {
        // ... 现有字段 ...
        AppUsages = _settingsService.Usage.AppUsages
            .Select(a => new AppUsageInfo
            {
                AppName = a.AppName,
                ProcessName = a.ProcessName,
                TotalSeconds = a.TotalSeconds,
                IsActive = a.IsActive
            })
            .OrderByDescending(a => a.TotalSeconds)
            .Take(10) // 只上报前10个应用
            .ToList()
    };
    return status;
}
```

### 4. UniApp 端显示

#### 4.1 创建设备状态详情组件
**文件**: `ParentControl.Web.UniApp/src/components/device/AppUsageList.vue` (新增)

```vue
<template>
  <view class="bg-white/90 rounded-2xl p-4 shadow-lg">
    <view class="flex items-center justify-between mb-4">
      <text class="text-lg font-semibold text-gray-800">应用使用统计</text>
      <text class="text-xs text-gray-500">今日</text>
    </view>

    <!-- 应用列表 -->
    <view v-if="appUsages.length === 0" class="py-8 text-center">
      <text class="text-gray-400">暂无应用使用数据</text>
    </view>

    <view v-else class="space-y-3">
      <view v-for="(app, index) in sortedAppUsages" :key="app.processName"
            class="flex items-center justify-between p-3 bg-gray-50 rounded-xl"
            :class="{ 'ring-2 ring-green-400': app.isActive }">
        <view class="flex items-center space-x-3">
          <view class="w-8 h-8 bg-indigo-100 rounded-lg flex items-center justify-center">
            <text class="text-indigo-600 font-bold">{{ index + 1 }}</text>
          </view>
          <view>
            <text class="font-medium text-gray-800 block">{{ app.appName || app.processName }}</text>
            <text class="text-xs text-gray-500">{{ app.processName }}</text>
          </view>
        </view>
        <view class="text-right">
          <text class="font-semibold text-gray-800 block">{{ formatDuration(app.totalSeconds) }}</text>
          <text v-if="app.isActive" class="text-xs text-green-600">使用中</text>
        </view>
      </view>
    </view>
  </view>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { useAppStore } from '@/stores/app'

const appStore = useAppStore()

const appUsages = computed(() => appStore.deviceStatus?.appUsages || [])

const sortedAppUsages = computed(() =>
  [...appUsages.value].sort((a, b) => b.totalSeconds - a.totalSeconds)
)

function formatDuration(seconds: number): string {
  const hours = Math.floor(seconds / 3600)
  const mins = Math.floor((seconds % 3600) / 60)
  if (hours > 0) return `${hours}小时${mins}分`
  return `${mins}分钟`
}
</script>
```

#### 4.2 在主页面添加应用使用组件
**文件**: `ParentControl.Web.UniApp/src/pages/index/index.vue`

```vue
<template>
  <!-- ... 现有内容 ... -->
  <template v-else>
    <!-- 当前选中的设备状态 -->
    <DeviceStatus />

    <!-- 应用使用统计（新增） -->
    <AppUsageList />

    <!-- 快速操作 -->
    <QuickActions />

    <!-- 配置管理 -->
    <ConfigForm />
  </template>
</template>

<script setup>
// 导入新增组件
import AppUsageList from '@/components/device/AppUsageList.vue'
</script>
```

### 5. 在 ParentControl 端查看

#### 5.1 创建应用使用统计窗体
**文件**: `parentcontrol/Forms/AppUsageForm.cs` (新增)

```csharp
public class AppUsageForm : Form
{
    private readonly SettingsService _settingsService;
    private ListView _appListView = null!;
    private System.Windows.Forms.Timer _refreshTimer = null!;

    public AppUsageForm(SettingsService settingsService)
    {
        _settingsService = settingsService;
        InitializeComponents();
        RefreshData();
    }

    private void InitializeComponents()
    {
        Text = "应用使用统计";
        Size = new Size(700, 500);
        StartPosition = FormStartPosition.CenterScreen;

        // 创建 ListView 显示应用列表
        _appListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true
        };

        _appListView.Columns.Add("应用名称", 200);
        _appListView.Columns.Add("进程名", 150);
        _appListView.Columns.Add("使用时长", 100);
        _appListView.Columns.Add("状态", 80);
        _appListView.Columns.Add("首次使用", 120);

        Controls.Add(_appListView);

        // 添加刷新按钮
        var btnRefresh = new Button
        {
            Text = "刷新",
            Dock = DockStyle.Bottom,
            Height = 40
        };
        btnRefresh.Click += (s, e) => RefreshData();
        Controls.Add(btnRefresh);

        // 定时刷新（每5秒）
        _refreshTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        _refreshTimer.Tick += (s, e) => RefreshData();
        _refreshTimer.Start();
    }

    private void RefreshData()
    {
        _appListView.Items.Clear();

        var usage = _settingsService.Usage;
        var sortedApps = usage.AppUsages
            .OrderByDescending(a => a.TotalSeconds)
            .ToList();

        foreach (var app in sortedApps)
        {
            var item = new ListViewItem(app.AppName);
            item.SubItems.Add(app.ProcessName);
            item.SubItems.Add(app.FormattedUsage);
            item.SubItems.Add(app.IsActive ? "活跃" : "-");
            item.SubItems.Add(app.FirstStartTime.ToString("HH:mm"));

            if (app.IsActive)
            {
                item.BackColor = Color.LightGreen;
            }

            _appListView.Items.Add(item);
        }

        Text = $"应用使用统计 - 共 {sortedApps.Count} 个应用";
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _refreshTimer?.Stop();
        _refreshTimer?.Dispose();
        base.OnFormClosing(e);
    }
}
```

#### 5.2 在托盘菜单添加入口
**文件**: `parentcontrol/MainForm.cs`

在上下文菜单中添加：
```csharp
_contextMenu.Items.Add(new ToolStripSeparator());
_contextMenu.Items.Add("应用使用统计", null, (s, e) => ShowAppUsageForm());

private void ShowAppUsageForm()
{
    var form = new AppUsageForm(_settingsService);
    form.ShowDialog();
}
```

### 6. 关键修改点汇总

| 文件 | 修改类型 | 说明 |
|------|---------|------|
| `parentcontrol/Models/AppUsageItem.cs` | 新增 | 应用使用记录模型 |
| `parentcontrol/Models/AppUsageSession.cs` | 新增 | 应用使用会话模型 |
| `parentcontrol/Models/DailyUsageRecord.cs` | 修改 | 添加 AppUsages 列表 |
| `parentcontrol/Services/AppTrackerService.cs` | 新增 | 应用跟踪服务 |
| `parentcontrol/Services/MonitorService.cs` | 修改 | 集成 AppTrackerService |
| `parentcontrol/Services/RemoteControlService.cs` | 修改 | 上报应用使用数据 |
| `parentcontrol/Services/SettingsService.cs` | 修改 | 保存/加载应用使用数据 |
| `parentcontrol/Forms/AppUsageForm.cs` | 新增 | 应用使用统计窗体 |
| `parentcontrol/MainForm.cs` | 修改 | 添加菜单入口 |
| `ParentControl.Shared.Protocol/Protocol/DeviceStatus.cs` | 修改 | 添加 AppUsages 字段 |
| `ParentControl.Web.UniApp/src/types/index.ts` | 修改 | 添加 TypeScript 类型 |
| `ParentControl.Web.UniApp/src/components/device/AppUsageList.vue` | 新增 | 应用使用列表组件 |
| `ParentControl.Web.UniApp/src/pages/index/index.vue` | 修改 | 添加组件引用 |

## 验证步骤

1. **编译测试**
   ```bash
   dotnet build parentcontrol/parentcontrol.csproj
   ```

2. **功能测试**
   - 启动应用，打开多个应用程序
   - 观察 `AppUsageForm` 是否正确显示应用列表
   - 检查活跃应用是否高亮显示
   - 切换应用窗口，观察时长是否正确累计

3. **数据持久化测试**
   - 关闭应用，重新打开
   - 验证应用使用数据是否正确加载
   - 检查日期变化时数据是否正确重置

4. **WebSocket 上报测试**
   - 启动 Cloud Server
   - 连接 UniApp，观察应用使用数据是否正确显示
   - 在 PC 端切换应用，观察 UniApp 端是否实时更新

5. **系统进程排除测试**
   - 确认 explorer.exe, dwm.exe 等系统进程不会被记录
   - 确认用户应用（如 chrome.exe, notepad.exe）正常记录

## 注意事项

1. **性能优化**
   - 应用检测每秒执行一次，使用轻量级 Win32 API
   - 数据保存使用节流机制（每30秒或应用切换时保存）
   - WebSocket 上报只发送前10个应用，避免消息过大

2. **隐私考虑**
   - 只记录应用名称和进程名，不记录窗口内容
   - 排除敏感系统进程
   - 数据本地存储，通过 WebSocket 只传输到用户自己的服务器

3. **异常处理**
   - 进程可能在检测时已经退出，需要 try-catch 保护
   - 获取进程路径可能失败（权限问题），需要优雅降级
