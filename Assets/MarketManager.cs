using UnityEngine;
using System.Collections.Generic;
using System.IO;

public class MarketManager : MonoBehaviour
{
    [System.Serializable]
    public class Resource
    {
        public string name;
        public float currentPrice;
        public float startPrice;
        public List<float> priceHistory = new List<float>();
    }

    // Вспомогательная структура для чтения JSON-массива через JsonUtility
    [System.Serializable]
    private class ResourceListWrapper { public List<Resource> items; }

    public List<Resource> resources = new List<Resource>();

    void Awake()
    {
        string path = Path.Combine(Application.dataPath, "market_data.json");

        if (File.Exists(path))
        {
            LoadFromJSON(path);
        }
        else
        {
            GeneratePlaceholderData();
        }
    }

    private void LoadFromJSON(string path)
    {
        try
        {
            string jsonContent = File.ReadAllText(path);
            string wrappedJson = "{\"items\":" + jsonContent + "}";
            ResourceListWrapper wrapper = JsonUtility.FromJson<ResourceListWrapper>(wrappedJson);

            if (wrapper != null && wrapper.items != null)
            {
                // ОЧИЩАЕМ старый список, чтобы не было дублей и путаницы в порядке
                resources.Clear();
                resources.AddRange(wrapper.items);

                Debug.Log($"<color=green>MarketManager:</color> Данные синхронизированы. Загружено {resources.Count} активов из JSON.");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("Ошибка при загрузке JSON: " + e.Message);
        }
    }

    private void GeneratePlaceholderData()
    {
        Debug.LogWarning("<color=yellow>MarketManager:</color> Файл данных не найден. Генерируем тестовый шум.");
        foreach (var res in resources)
        {
            if (res.priceHistory.Count == 0)
                res.priceHistory.Add(res.currentPrice);

            for (int i = 0; i < 10; i++)
                res.priceHistory.Add(res.currentPrice + Random.Range(-res.currentPrice * 0.05f, res.currentPrice * 0.05f));
        }
    }

    // Позволяет обновить данные прямо в редакторе через ПКМ по компоненту
    [ContextMenu("Force Reload JSON")]
    private void ManualLoad()
    {
        string path = Path.Combine(Application.dataPath, "market_data.json");
        LoadFromJSON(path);
    }
}