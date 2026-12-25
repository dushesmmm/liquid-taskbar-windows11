using System.Text.Json;
using System.Text.Json.Serialization;
using WindowsBar.Sys;

namespace WindowsBar;

/// <summary>Чтение и запись своих файлов. Код готовит компилятор: собирать его при запуске стоило 100 мс.</summary>
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(Limits))]
[JsonSerializable(typeof(Dictionary<string, int>))]
[JsonSerializable(typeof(List<PinnedClip>))]
partial class Json : JsonSerializerContext
{
    /// <summary>С отступами и русскими буквами, чтобы файл можно было поправить руками.</summary>
    public static Json Pretty { get; } = new(new JsonSerializerOptions
    {
        WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });
}
