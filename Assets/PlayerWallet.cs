using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using System.Linq;

public class PlayerWallet : MonoBehaviour
{
    [Header("Начальные настройки")]
    public float money = 10000f;

    // Класс для хранения данных о конкретном активе в инвентаре
    [System.Serializable]
    public class AssetHolding
    {
        public float amount;      // Количество (сколько штук куплено)
        public float totalSpent;  // Сколько всего денег потрачено на этот актив (сумма всех покупок)

        // Средняя цена покупки (полезно для аналитики, если захочешь добавить)
        public float AveragePrice => amount > 0 ? totalSpent / amount : 0;
    }

    // Словарь: Название актива -> Данные о владении
    public Dictionary<string, AssetHolding> holdings = new Dictionary<string, AssetHolding>();

    private MarketManager market;
    private Label balanceLabel;

    void Start()
    {
        market = FindFirstObjectByType<MarketManager>();

        // Находим лейбл баланса в UI при старте
        var uiDoc = FindFirstObjectByType<UIDocument>();
        if (uiDoc != null)
        {
            balanceLabel = uiDoc.rootVisualElement.Q<Label>("BalanceLabel");
        }

        UpdateUI();
    }

    // Метод обновления текста баланса на экране
    public void UpdateUI()
    {
        if (balanceLabel != null)
        {
            balanceLabel.text = $"Баланс: ${money:N2}";
        }
    }

    // ЛОГИКА ПОКУПКИ
    public bool Buy(string assetName, float amount)
    {
        if (market == null) return false;

        // Ищем ресурс в базе маркета
        var res = market.resources.Find(r => r.name == assetName);
        if (res == null) return false;

        float cost = res.currentPrice * amount;

        if (money >= cost)
        {
            money -= cost;

            // Если такого актива еще нет в словаре — создаем запись
            if (!holdings.ContainsKey(assetName))
            {
                holdings[assetName] = new AssetHolding();
            }

            // Добавляем количество и увеличиваем сумму вложений
            holdings[assetName].amount += amount;
            holdings[assetName].totalSpent += cost;

            UpdateUI();
            Debug.Log($"<color=green>Wallet:</color> Куплено {amount} {assetName} за ${cost:N2}");
            return true;
        }

        Debug.LogWarning("Wallet: Недостаточно средств!");
        return false;
    }

    // ЛОГИКА ПРОДАЖИ
    public bool Sell(string assetName, float amount)
    {
        // Проверяем, есть ли вообще такой актив и хватает ли его количества
        if (holdings.ContainsKey(assetName) && holdings[assetName].amount >= amount)
        {
            var res = market.resources.Find(r => r.name == assetName);
            if (res == null) return false;

            float revenue = res.currentPrice * amount;
            money += revenue;

            // Важный момент: при частичной продаже мы должны уменьшить totalSpent пропорционально.
            // Это нужно, чтобы процент прибыли в портфеле считался корректно.
            float sellRatio = amount / holdings[assetName].amount;
            holdings[assetName].totalSpent -= (holdings[assetName].totalSpent * sellRatio);

            holdings[assetName].amount -= amount;

            // Если актива стало 0, можно оставить его в словаре с нулевыми значениями 
            // или удалить, если хочешь, чтобы он исчезал из списка портфеля.

            UpdateUI();
            Debug.Log($"<color=red>Wallet:</color> Продано {amount} {assetName} за ${revenue:N2}");
            return true;
        }

        Debug.LogWarning("Wallet: Нечего продавать или недостаточно количества!");
        return false;
    }
}