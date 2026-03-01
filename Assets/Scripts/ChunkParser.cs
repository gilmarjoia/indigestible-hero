using System;
using System.Collections.Generic;
using System.Xml;
using System.IO;
using UnityEngine;

/// <summary>
/// Deserializes chunk XML files into ChunkData plain-old-data objects.
/// 
/// Expected XML schema:
/// <ChunkData difficultyTag="2" biome="Estomago" length="20">
///   <Objects>
///     <Object type="Obstacle" prefabName="AcidPool" lane="1" z="5.0" tag="Obstacle"/>
///     <Object type="Coin"     prefabName="Coin"     lane="0" z="3.0" tag="Coin"/>
///   </Objects>
/// </ChunkData>
/// </summary>
public static class ChunkParser
{
    public static ChunkData Parse(string xmlContent)
    {
        var doc = new XmlDocument();
        doc.LoadXml(xmlContent);

        XmlElement root = doc.DocumentElement;
        if (root == null) throw new Exception("[ChunkParser] XML root element is null.");

        var data = new ChunkData
        {
            DifficultyTag = int.Parse(root.GetAttribute("difficultyTag")),
            Biome         = root.GetAttribute("biome"),
            Length        = float.Parse(root.GetAttribute("length"),
                                        System.Globalization.CultureInfo.InvariantCulture)
        };

        XmlNodeList objectNodes = root.SelectNodes("Objects/Object");
        if (objectNodes != null)
        {
            foreach (XmlNode node in objectNodes)
            {
                var obj = new ChunkObjectData
                {
                    Type       = node.Attributes["type"]?.Value ?? "Unknown",
                    PrefabName = node.Attributes["prefabName"]?.Value ?? "",
                    Lane       = int.Parse(node.Attributes["lane"]?.Value ?? "1"),
                    Z          = float.Parse(node.Attributes["z"]?.Value ?? "0",
                                             System.Globalization.CultureInfo.InvariantCulture),
                    Tag        = node.Attributes["tag"]?.Value ?? ""
                };
                data.Objects.Add(obj);
            }
        }

        return data;
    }

    /// <summary>Load all XML chunk files for a given biome from Resources/Chunks/&lt;biome&gt;/</summary>
    public static List<ChunkData> LoadBiomeChunks(string biome)
    {
        var results = new List<ChunkData>();
        TextAsset[] assets = Resources.LoadAll<TextAsset>($"Chunks/{biome}");

        foreach (var asset in assets)
        {
            try
            {
                results.Add(Parse(asset.text));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ChunkParser] Failed to parse {asset.name}: {ex.Message}");
            }
        }

        Debug.Log($"[ChunkParser] Loaded {results.Count} chunks for biome '{biome}'.");
        return results;
    }
}

// ─── Data Structures ──────────────────────────────────────────────────────────
[Serializable]
public class ChunkData
{
    public int              DifficultyTag;
    public string           Biome;
    public float            Length;
    public List<ChunkObjectData> Objects = new List<ChunkObjectData>();
}

[Serializable]
public class ChunkObjectData
{
    public string Type;        // "Obstacle", "Coin", "Hazard"
    public string PrefabName;  // Name inside Resources/Prefabs/
    public int    Lane;        // 0 = left, 1 = center, 2 = right
    public float  Z;           // Local Z offset within the chunk
    public string Tag;         // Unity tag to assign on spawn
}
