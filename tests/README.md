# 单元测试

测试直接通过反射调用编译后的模组方法，不修改游戏文件。需要本机游戏及 BepInEx DLL、.NET 10 SDK，并先运行 `./PortraitStatus/build.ps1` 编译 `PortraitStatus/PortraitStatus.dll`。

在仓库根目录运行 `dotnet run --project tests`。默认使用本机的 `D:\Program Files (x86)\Steam\steamapps\common\MindOverMagic`；如游戏路径不同，设置环境变量 `MOM_GAME_DIR`。

当前测试覆盖状态排序和待办存储往返。它们运行于 .NET 测试进程，不覆盖 Unity 生命周期、游戏真实 UI、鼠标交互或实际游戏存档加载。
