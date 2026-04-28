using UnityEngine;
using System.Collections.Generic;

public class MarketTicker : MonoBehaviour
{
    private MarketManager marketManager;
    private MarketUI marketUI;

    [Header("Настройки движения")]
    [Tooltip("Частота обновления цен в секундах (0.5 = 2 раза в секунду)")]
    public float tickInterval = 0.5f;

    [Tooltip("Максимальное изменение цены за один тик (0.01 = 1%)")]
    public float volatility = 0.005f;

    private float timer;

    void Start()
    {
        marketManager = FindFirstObjectByType<MarketManager>();
        marketUI = FindFirstObjectByType<MarketUI>();

        if (marketManager == null)
        {
            Debug.LogError("MarketTicker: Не найден MarketManager на сцене!");
        }
    }

    void Update()
    {
        timer += Time.deltaTime;

        if (timer >= tickInterval)
        {
            UpdateMarketPrices();
            timer = 0;
        }
    }

    void UpdateMarketPrices()
    {
        if (marketManager == null || marketManager.resources.Count == 0) return;

        foreach (var res in marketManager.resources)
        {
            // Рассчитываем случайное изменение (от -volatility до +volatility)
            float changePercent = Random.Range(-volatility, volatility);
            float changeAmount = res.currentPrice * changePercent;

            // Обновляем текущую цену
            res.currentPrice += changeAmount;

            // Чтобы цена не ушла в ноль или минус
            if (res.currentPrice < 0.01f) res.currentPrice = 0.01f;

            // Добавляем новую точку в историю цен для графика
            res.priceHistory.Add(res.currentPrice);

            // Ограничиваем историю (например, последние 300 точек), чтобы память не забивалась
            if (res.priceHistory.Count > 300)
            {
                res.priceHistory.RemoveAt(0);
            }
        }

        // Просим UI обновить цифры в списке и перерисовать график
        if (marketUI != null)
        {
            marketUI.RefreshPrices();
            marketUI.UpdatePortfolioData(); // Обновляем данные в открытом портфеле
        }
    }
}