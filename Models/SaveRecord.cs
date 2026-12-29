using System.Text.Json;
using System.Text.Json.Serialization;

namespace DndEncounters;

// Версия относится к формату записи, независимо от редакции D&D.
// Необязательные поля совместимы. При несовместимом изменении нужна новая версия
// и явное чтение предыдущей схемы до сохранения.
public abstract class SaveRecord
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyOrder(-1)]
    public int SchemaVersion
    {
        get => CurrentSchemaVersion;
        init
        {
            if (value != CurrentSchemaVersion)
                throw new UnsupportedSchemaException(value);
            HasStoredVersion = true;
        }
    }

    // У старых карточек и сцен поле отсутствует, поэтому init не вызывается.
    internal bool HasStoredVersion { get; private set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; set; }
}

internal sealed class UnsupportedSchemaException(int version)
    : JsonException($"Версия формата {version} не поддерживается. Поддерживается версия {SaveRecord.CurrentSchemaVersion}.");
