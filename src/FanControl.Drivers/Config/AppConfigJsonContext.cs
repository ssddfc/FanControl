using System.Text.Json.Serialization;
using FanControl.Abstractions;

namespace FanControl.Drivers.Config;

/// <summary>AppConfig 的源生成序列化上下文：避免冷启动时反射建元数据与 JIT。</summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppConfig))]
internal partial class AppConfigJsonContext : JsonSerializerContext
{
}
