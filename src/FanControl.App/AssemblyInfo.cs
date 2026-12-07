using System.Runtime.CompilerServices;

// 允许无硬件的 UI 冒烟测试直接构造主窗口与方案管理对话框。
[assembly: InternalsVisibleTo("fancontrol-tests")]
