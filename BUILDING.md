# 构建主要源码

需要 .NET 9 SDK 和本机游戏及 BaseLib 的引用程序集。复制 `local.props.example` 为 `local.props`，填写本机游戏和 BaseLib 对应目录。

## 兼容实现与加载器

为 0.107.1、0.111.0、0.113.0 和 0.114.0 四组版本准备各自的本地引用。加载器的项目文件将读取 `compatibility/api1071/sts2.dll` 作为引用，并嵌入四组实现。以下 PowerShell 示例假设各版本的游戏 DLL 和 BaseLib.dll 已由你放进对应的引用目录。

```powershell
foreach ($target in '1071', '1110', '1130', '1140') {
  $api = (Resolve-Path "compatibility/api$target").Path
  dotnet build src/Ronova.csproj -c Release --no-incremental "-p:CompatTarget=$target" "-p:GameApiDir=$api" "-p:BaseLibDir=$api"
  if ($LASTEXITCODE -ne 0) { throw "Build failed for $target" }
  $out = "artifacts/variants/$target"
  New-Item -ItemType Directory -Force $out | Out-Null
  Copy-Item src/bin/Release/net9.0/Ronova.Implementation.dll $out
}
dotnet build loader/Ronova.Loader.csproj -c Release
```

## 规则测试

```powershell
dotnet run --project tests/Ronova.Core.Tests.csproj -c Release
```

规则测试独立于游戏进程。完整资源包随 Steam 工坊版本提供。

## 八语同步检查

运行 `python -X utf8 scripts/Check-Localization.py`。变更文本后核对全部九个语言目录，再加 `--approve` 更新锁文件。西班牙西语使用 spa，拉美西语使用 esp。
