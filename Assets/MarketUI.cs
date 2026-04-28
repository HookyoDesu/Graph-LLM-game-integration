using UnityEngine;
using UnityEngine.UIElements;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class MarketUI : MonoBehaviour
{
    [Header("Настройки шаблонов")]
    public VisualTreeAsset rowTemplate;

    private ListView listView;          // Левый список (Рынок)
    private ListView portfolioList;     // Правый список (Портфель)
    private VisualElement portfolioWindow;
    private Label infoLabel;

    private MarketManager marketManager;
    private UIChartRenderer chartRenderer;
    private PlayerWallet wallet;

    private string currentSelectedName = "";
    private bool buttonsBound = false;

    void OnEnable()
    {
        marketManager = FindFirstObjectByType<MarketManager>();
        chartRenderer = GetComponent<UIChartRenderer>();
        wallet = FindFirstObjectByType<PlayerWallet>();

        var root = GetComponent<UIDocument>().rootVisualElement;
        listView = root.Q<ListView>("CryptoList");

        if (listView != null && marketManager != null)
        {
            listView.makeItem = () => rowTemplate.Instantiate();

            // ВОЗВРАЩАЕМ КРАСИВОЕ ОТОБРАЖЕНИЕ СЛЕВА
            listView.bindItem = (element, i) => {
                if (i >= marketManager.resources.Count) return;
                var res = marketManager.resources[i];

                element.Q<Label>("AssetName").text = res.name;
                element.Q<Label>("AssetPrice").text = $"${res.currentPrice:N2}";

                var percentLabel = element.Q<Label>("AssetPercent");
                if (res.priceHistory != null && res.priceHistory.Count > 1)
                {
                    float prevPrice = res.priceHistory[res.priceHistory.Count - 2];
                    float diff = res.currentPrice - prevPrice;
                    float percent = (diff / prevPrice) * 100f;

                    percentLabel.text = (percent >= 0 ? "+" : "") + $"{percent:F2}%";
                    percentLabel.style.color = percent >= 0 ? new Color(0.1f, 0.8f, 0.4f) : new Color(0.9f, 0.2f, 0.3f);
                }
                else
                {
                    percentLabel.text = "0.00%";
                    percentLabel.style.color = Color.gray;
                }
            };

            listView.itemsSource = marketManager.resources;
            listView.fixedItemHeight = 50;

            listView.selectionChanged += (objects) => {
                var selected = listView.selectedItem as MarketManager.Resource;
                if (selected != null)
                {
                    currentSelectedName = selected.name;
                    chartRenderer.selectedResource = selected.name;
                    chartRenderer.Redraw();
                }
            };
        }
    }

    public void RefreshPrices()
    {
        listView?.RefreshItems();
        // Если окно портфеля открыто, обновляем данные в нем
        if (portfolioWindow != null && portfolioWindow.style.display == DisplayStyle.Flex)
        {
            UpdatePortfolioData();
        }
    }

    void Update()
    {
        if (!buttonsBound)
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null) return;

            portfolioWindow = root.Q<VisualElement>("PortfolioContainer");
            portfolioList = root.Q<ListView>("PortfolioList");
            infoLabel = root.Q<Label>("InfoLabel");

            Button buyBtn = root.Q<Button>("BuyButton");
            Button sellBtn = root.Q<Button>("SellButton");
            Button portBtn = root.Q<Button>("PortfolioBtn");
            Button closeBtn = root.Q<Button>("ClosePortfolio");

            if (buyBtn != null && sellBtn != null && portBtn != null)
            {
                buyBtn.clicked += () => {
                    string target = GetTarget();
                    if (wallet.Buy(target, 1f))
                    {
                        ShowNotif($"КУПЛЕНО: 1 {target}", true);
                        UpdatePortfolioData();
                    }
                    else ShowNotif("НЕДОСТАТОЧНО СРЕДСТВ", false);
                };

                sellBtn.clicked += () => {
                    string target = GetTarget();
                    if (wallet.Sell(target, 1f))
                    {
                        ShowNotif($"ПРОДАНО: 1 {target}", true);
                        UpdatePortfolioData();
                    }
                    else ShowNotif("НЕЧЕГО ПРОДАВАТЬ", false);
                };

                portBtn.clicked += () => {
                    bool isHidden = portfolioWindow.style.display == DisplayStyle.None;
                    portfolioWindow.style.display = isHidden ? DisplayStyle.Flex : DisplayStyle.None;
                    if (isHidden) UpdatePortfolioData();
                };

                if (closeBtn != null) closeBtn.clicked += () => portfolioWindow.style.display = DisplayStyle.None;

                // Настройка списка портфеля
                if (portfolioList != null) portfolioList.makeItem = () => rowTemplate.Instantiate();

                buttonsBound = true;
            }
        }
    }

    private string GetTarget() => !string.IsNullOrEmpty(currentSelectedName) ? currentSelectedName : chartRenderer.selectedResource;

    public void UpdatePortfolioData()
    {
        if (portfolioList == null || wallet == null) return;

        var owned = wallet.holdings.Where(h => h.Value.amount > 0.0001f).ToList();
        portfolioList.itemsSource = owned;

        portfolioList.bindItem = (element, i) => {
            if (i >= owned.Count) return;
            var entry = owned[i];
            var res = marketManager.resources.Find(r => r.name == entry.Key);

            // 1. Название актива и кол-во (Делаем красиво)
            element.Q<Label>("AssetName").text = $"{entry.Key}\n<size=10>({entry.Value.amount:F2} шт.)</size>";

            // 2. Блок цен (используем AssetPrice)
            float spent = entry.Value.totalSpent;
            float currentVal = entry.Value.amount * (res != null ? res.currentPrice : 0);

            // Форматируем: Вход сверху, Текущая снизу для компактности
            element.Q<Label>("AssetPrice").text = $"In: ${spent:N0}\nNow: ${currentVal:N0}";
            element.Q<Label>("AssetPrice").style.unityTextAlign = TextAnchor.MiddleLeft;

            // 3. Процент прибыли
            var pLabel = element.Q<Label>("AssetPercent");
            float p = spent > 0 ? ((currentVal - spent) / spent) * 100f : 0;

            pLabel.text = (p >= 0 ? "+" : "") + $"{p:F1}%";
            pLabel.style.color = p >= 0 ? new Color(0.1f, 0.8f, 0.4f) : new Color(0.9f, 0.2f, 0.3f);
        };

        portfolioList.RefreshItems();
    }

    public void ShowNotif(string t, bool s)
    {
        if (infoLabel == null) return;
        StopAllCoroutines();
        infoLabel.text = t;
        infoLabel.style.backgroundColor = s ? new Color(0.1f, 0.5f, 0.2f, 0.9f) : new Color(0.7f, 0.1f, 0.1f, 0.9f);
        infoLabel.style.display = DisplayStyle.Flex;
        StartCoroutine(HideNotif());
    }

    IEnumerator HideNotif() { yield return new WaitForSeconds(5f); infoLabel.style.display = DisplayStyle.None; }
}