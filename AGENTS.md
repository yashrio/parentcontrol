# AGENTS.md - ParentControl 项目指南

本文档为 AI 编码代理提供项目上下文和开发指南。

## 项目概述

**ParentControl** 是一个 .NET 10 Windows Forms 桌面应用程序，用于家长控制功能。

- **框架**: .NET 10 (net10.0-windows)
- **应用类型**: Windows Forms 桌面应用
- **语言**: C# (启用 nullable 引用类型)
- **隐式 Usings**: 已启用

## 构建命令

```bash
# 构建项目
dotnet build

# 构建特定配置
dotnet build -c Release
dotnet build -c Debug

# 运行应用程序
dotnet run --project parentcontrol/parentcontrol.csproj

# 清理构建输出
dotnet clean

# 发布应用程序（独立部署）
dotnet publish -c Release -r win-x64 --self-contained

# 恢复 NuGet 包
dotnet restore
```

## 测试命令

```bash
# 运行所有测试
dotnet test

# 运行特定测试项目
dotnet test parentcontrol.Tests/parentcontrol.Tests.csproj

# 运行特定测试类
dotnet test --filter "FullyQualifiedName~ClassName"

# 运行特定测试方法
dotnet test --filter "FullyQualifiedName~ClassName.MethodName"

# 运行测试并生成覆盖率报告
dotnet test --collect:"XPlat Code Coverage"
```

## 项目结构

```
parentcontrol/
├── parentcontrol.slnx          # 解决方案文件
├── AGENTS.md                   # 本文档
└── parentcontrol/              # 主项目目录
    ├── parentcontrol.csproj    # 项目配置文件
    ├── Program.cs              # 应用程序入口点
    ├── Form1.cs                # 主窗体逻辑
    ├── Form1.Designer.cs       # 窗体设计器代码（自动生成）
    └── Form1.resx              # 窗体资源文件
```

## 代码风格指南

### 命名约定

```csharp
// 类、接口、枚举、方法、属性、命名空间 - PascalCase
public class UserManager { }
public interface IUserService { }
public enum UserRole { }
public void GetUserById() { }
public string UserName { get; set; }

// 私有字段 - _camelCase (前缀下划线)
private readonly IUserService _userService;
private string _lastError;

// 局部变量、参数 - camelCase
var userName = "test";
public void ProcessData(string inputPath) { }

// 常量 - PascalCase 或全大写
public const int MaxRetryCount = 3;
private const string DEFAULT_PATH = "C:\\";

// 事件处理程序 - On + EventName
private void OnButtonClick(object sender, EventArgs e) { }

// 控件命名 - 描述性名称 + 类型后缀
// 按钮: btnSubmit, btnSave, btnCancel
// 文本框: txtUsername, txtPassword
// 标签: lblStatus, lblMessage
// 列表: lstUsers, cmbRoles
```

### 导入和命名空间

```csharp
// 1. System 命名空间优先
using System;
using System.Collections.Generic;
using System.Linq;

// 2. Microsoft 命名空间
using Microsoft.Win32;

// 3. 第三方库命名空间
using Newtonsoft.Json;

// 4. 项目内部命名空间
using ParentControl.Services;
using ParentControl.Models;
```

**注意**: 项目启用了 ImplicitUsings，以下命名空间自动导入，无需手动添加：
- System, System.Collections.Generic, System.Drawing
- System.IO, System.Linq, System.Net.Http
- System.Threading, System.Threading.Tasks, System.Windows.Forms

### 代码格式化

```csharp
// 大括号风格 - Allman 风格（大括号独占一行）
public void Method()
{
    if (condition)
    {
        // 代码
    }
    else
    {
        // 代码
    }
}

// 缩进 - 4 空格
public class Example
{
    private int _value;
    
    public void Method()
    {
        var sum = _value + 
                  anotherValue;
    }
}

// 使用 var 当类型明显时
var user = new User();
var count = users.Count;

// 显式类型当类型不明显时
User? result = await _userService.FindAsync(id);
```

### Null 安全处理

项目启用了 Nullable 引用类型，必须正确处理 null：

```csharp
// 可空引用类型使用 ?
public string? OptionalName { get; set; }

// 非空引用类型必须初始化
public string RequiredName { get; set; } = string.Empty;

// 使用 null 条件运算符
var length = user?.Name?.Length ?? 0;

// 使用 null 合并运算符
var name = input ?? "Default";

// 使用模式匹配检查 null
if (user is null)
{
    return;
}

if (user is not null)
{
    // 使用 user
}

// 方法参数验证
public void Process(string input)
{
    ArgumentNullException.ThrowIfNull(input);
    // 或
    if (string.IsNullOrEmpty(input))
    {
        throw new ArgumentException("Input cannot be null or empty.", nameof(input));
    }
}
```

### 错误处理

```csharp
// 使用特定异常类型
public User GetUser(int id)
{
    var user = _repository.Find(id);
    if (user is null)
    {
        throw new UserNotFoundException($"User with ID {id} not found.");
    }
    return user;
}

// try-catch 用于可恢复错误
public bool TryLoadSettings()
{
    try
    {
        var settings = File.ReadAllText(_settingsPath);
        _settings = JsonSerializer.Deserialize<AppSettings>(settings);
        return true;
    }
    catch (FileNotFoundException)
    {
        // 使用默认设置
        _settings = new AppSettings();
        return true;
    }
    catch (JsonException ex)
    {
        _logger.LogError(ex, "Failed to parse settings file");
        return false;
    }
}

// 使用 using 语句管理资源
using var stream = File.OpenRead(path);
using var reader = new StreamReader(stream);
```

### 异步编程

```csharp
// 异步方法使用 async/await
public async Task<User?> GetUserAsync(int id)
{
    return await _userService.FindAsync(id);
}

// 异步事件处理程序
private async void OnLoadButtonClick(object sender, EventArgs e)
{
    try
    {
        await LoadDataAsync();
    }
    catch (Exception ex)
    {
        MessageBox.Show($"Error: {ex.Message}", "Error", 
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}

// 使用 ConfigureAwait(false) 在库代码中
public async Task<string> LoadContentAsync(string path)
{
    return await File.ReadAllTextAsync(path).ConfigureAwait(false);
}

// 注意: Windows Forms UI 代码不需要 ConfigureAwait(false)
```

### Windows Forms 特定指南

```csharp
// 控件初始化在 InitializeComponent() 之后
public Form1()
{
    InitializeComponent();
    // 在这里进行额外初始化
}

// 跨线程 UI 更新
private void UpdateStatusLabel(string text)
{
    if (lblStatus.InvokeRequired)
    {
        lblStatus.Invoke(() => UpdateStatusLabel(text));
        return;
    }
    lblStatus.Text = text;
}

// 资源清理
protected override void Dispose(bool disposing)
{
    if (disposing)
    {
        _timer?.Dispose();
        _cancellationTokenSource?.Dispose();
    }
    base.Dispose(disposing);
}
```

## 文件组织

- **Form 文件**: 每个窗体三个文件 (.cs, .Designer.cs, .resx)
- **代码分离**: 业务逻辑在 .cs 文件，UI 设计在 .Designer.cs
- **不要手动编辑 Designer.cs**: 使用 Visual Studio 设计器

## 最佳实践

1. **单一职责**: 每个类只负责一个功能
2. **依赖注入**: 使用构造函数注入依赖项
3. **日志记录**: 记录关键操作和错误
4. **资源管理**: 使用 `using` 语句管理 IDisposable 对象
5. **线程安全**: 跨线程访问 UI 控件时使用 Invoke
6. **配置管理**: 使用 appsettings.json 或 Settings.settings

## 常用 NuGet 包建议

```xml
<!-- 日志 -->
<PackageReference Include="Microsoft.Extensions.Logging" Version="9.0.0" />

<!-- JSON 处理 -->
<PackageReference Include="System.Text.Json" Version="9.0.0" />

<!-- 单元测试 -->
<PackageReference Include="xunit" Version="2.*" />
<PackageReference Include="Moq" Version="4.*" />
```

## 注意事项

- 目标框架为 .NET 10，确保使用最新的 C# 语言特性
- Windows Forms 仅支持 Windows 平台
- Designer.cs 文件由设计器自动生成，不要手动修改
- 始终正确处理 nullable 引用类型警告
