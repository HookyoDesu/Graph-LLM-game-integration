using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Linq;

public class NewsAIController : MonoBehaviour
{
    private string apiUrl = "http://localhost:1234/v1/chat/completions";
    private MarketManager market;
    private MarketUI ui;
    private PlayerWallet wallet;

    [Header("Настройки ИИ")]
    public float eventFrequency = 45f;

    // Внутренний класс для разбора JSON-ответа от самой модели
    [System.Serializable]
    public class AIContent
    {
        public string type;
        public string text;
        public float value;
        public string target;
    }

    void Start()
    {
        market = Object.FindFirstObjectByType<MarketManager>();
        ui = Object.FindFirstObjectByType<MarketUI>();
        wallet = Object.FindFirstObjectByType<PlayerWallet>();

        if (market != null && ui != null && wallet != null)
        {
            Debug.Log("<color=green>NewsAI:</color> Системы синхронизированы. Структурированный режим активен.");
            InvokeRepeating(nameof(TriggerAIEvent), 10f, eventFrequency);
        }
        else
        {
            Debug.LogError("NewsAI: Критические компоненты не найдены!");
        }
    }

    void TriggerAIEvent() => StartCoroutine(SendStateToLLM());

    IEnumerator SendStateToLLM()
    {
        // Подготовка данных для ИИ
        string marketStatus = string.Join("; ", market.resources.Select(r => $"{r.name}:${r.currentPrice:F0}"));
        string inv = string.Join(",", wallet.holdings.Where(h => h.Value.amount > 0).Select(h => $"{h.Key}:{h.Value.amount:F1}"));

        string userPrompt = $"РЫНОК: {marketStatus}. ИГРОК (Баланс:${wallet.money:F0}, Портфель:{inv}). Создай событие.";

        AIRequest requestData = new AIRequest
        {
            temperature = 0.1f, // Низкая температура для стабильности
            messages = new List<AIMessage> {
                new AIMessage { role = "user", content = userPrompt }
            }
        };

        string jsonBody = JsonUtility.ToJson(requestData);

        using (UnityWebRequest request = new UnityWebRequest(apiUrl, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                ParseResponse(request.downloadHandler.text);
            }
            else
            {
                Debug.LogWarning("NewsAI: Сервер LM Studio недоступен.");
            }
        }
    }

    void ParseResponse(string jsonResponse)
    {
        try
        {
            // 1. Распаковываем стандартный конверт ChatCompletion
            AIResponse response = JsonUtility.FromJson<AIResponse>(jsonResponse);
            string rawContent = response.choices[0].message.content;

            // 2. Распаковываем структурированное содержимое (JSON внутри JSON)
            AIContent data = JsonUtility.FromJson<AIContent>(rawContent);

            if (data != null)
            {
                ExecuteEvent(data);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"Ошибка обработки структурированного вывода: {e.Message}\nОтвет: {jsonResponse}");
        }
    }

    void ExecuteEvent(AIContent data)
    {
        bool isPositive = data.value >= 0;

        if (data.type == "PRICE")
        {
            var res = market.resources.Find(r => r.name.ToLower() == data.target.ToLower());
            if (res != null)
            {
                // Применяем изменение цены
                float percent = Mathf.Clamp(data.value, -50f, 100f);
                res.currentPrice *= (1f + (percent / 100f));
                res.priceHistory.Add(res.currentPrice);

                Debug.Log($"<color=lime>[AI SUCCESS]</color> {res.name} изменен на {percent}%");
                ui.ShowNotif($"{data.text} ({percent:F0}%)", isPositive);
            }
            else
            {
                Debug.LogWarning($"[AI] Ресурс {data.target} не найден.");
            }
        }
        else if (data.type == "MONEY")
        {
            wallet.money += data.value;
            if (wallet.money < 0) wallet.money = 0;
            wallet.UpdateUI();

            Debug.Log($"<color=yellow>[AI SUCCESS]</color> Деньги изменены на {data.value}$");
            ui.ShowNotif($"{data.text} ({(isPositive ? "+" : "")}{data.value}$)", isPositive);
        }

        ui.RefreshPrices();
        ui.UpdatePortfolioData();
    }
}

// СИСТЕМНЫЕ КЛАССЫ ДЛЯ СЕРИАЛИЗАЦИИ
[System.Serializable]
public class AIRequest { public List<AIMessage> messages; public float temperature; }

[System.Serializable]
public class AIResponse { public AIChoice[] choices; }

[System.Serializable]
public class AIChoice { public AIMessage message; }

[System.Serializable]
public class AIMessage { public string role; public string content; }