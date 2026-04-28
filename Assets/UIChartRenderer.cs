using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;
using System.Linq;

public class UIChartRenderer : MonoBehaviour
{
    private VisualElement chartContainer;
    private MarketManager marketManager;
    private Label priceTooltip;

    public string selectedResource = "Bitcoin";

    [Header("Colors")]
    public Color colorMA7 = new Color(1f, 0.84f, 0f);
    public Color colorMA25 = new Color(1f, 0f, 1f);
    public Color colorMA99 = new Color(0.5f, 0f, 1f);
    public Color gridColor = new Color(0.15f, 0.15f, 0.15f);
    public Color crosshairColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);

    private Vector2 localMousePos;
    private bool isHovering = false;

    void OnEnable()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;
        chartContainer = root.Q<VisualElement>("ChartContainer");
        marketManager = FindFirstObjectByType<MarketManager>();

        // Создаем подсказку цены
        priceTooltip = new Label();
        priceTooltip.style.position = Position.Absolute;
        priceTooltip.style.backgroundColor = new Color(0.1f, 0.1f, 0.1f, 0.9f);
        priceTooltip.style.color = Color.white;
        priceTooltip.style.paddingLeft = 6;
        priceTooltip.style.paddingRight = 6;
        priceTooltip.style.paddingTop = 2;
        priceTooltip.style.paddingBottom = 2;
        priceTooltip.style.fontSize = 12;
        priceTooltip.style.borderBottomLeftRadius = 4;
        priceTooltip.style.borderTopRightRadius = 4;
        priceTooltip.style.visibility = Visibility.Hidden;

        // ВАЖНО: игнорируем мышь, чтобы не было конфликтов при наведении
        priceTooltip.pickingMode = PickingMode.Ignore;

        chartContainer.Add(priceTooltip);

        chartContainer.generateVisualContent += OnGenerateVisualContent;

        chartContainer.RegisterCallback<PointerMoveEvent>(evt => {
            localMousePos = evt.localPosition;
            isHovering = true;
        });

        chartContainer.RegisterCallback<PointerLeaveEvent>(evt => {
            isHovering = false;
            priceTooltip.style.visibility = Visibility.Hidden;
        });
    }

    void Update()
    {
        if (chartContainer == null || marketManager == null) return;

        if (isHovering)
        {
            chartContainer.MarkDirtyRepaint();
            UpdateTooltipPosition();

            // --- НОВАЯ ЛОГИКА ТУТ ---
            var res = marketManager.resources.Find(r => r.name == selectedResource);
            if (res != null && res.priceHistory.Count > 0)
            {
                float width = chartContainer.contentRect.width;
                float height = chartContainer.contentRect.height;
                int maxPoints = 180;

                // Те же расчеты диапазона цен, что и в отрисовке
                var data = res.priceHistory.Skip(Mathf.Max(0, res.priceHistory.Count - maxPoints)).ToList();
                float maxPriceData = data.Max();
                float minPriceData = data.Min();
                float padding = (maxPriceData - minPriceData) * 0.1f;
                float maxPrice = maxPriceData + padding;
                float minPrice = minPriceData - padding;
                float priceRange = (maxPrice - minPrice < 0.001f) ? 1f : maxPrice - minPrice;

                // Вычисляем цену под мышкой
                float normalizedY = 1f - (localMousePos.y / height);
                float priceUnderMouse = minPrice + (normalizedY * priceRange);

                // Теперь здесь МОЖНО менять текст и видимость
                priceTooltip.text = $"${priceUnderMouse:N2}";
                priceTooltip.style.visibility = Visibility.Visible;
            }
        }
    }

    void UpdateTooltipPosition()
    {
        if (priceTooltip == null) return;
        // НОВЫЙ СПОСОБ ДЛЯ UNITY 6:
        // Используем style.translate. Значения — это X и Y смещения.
        priceTooltip.style.translate = new Translate(localMousePos.x + 15, localMousePos.y - 25);
    }

    public void Redraw()
    {
        chartContainer?.MarkDirtyRepaint();
    }

    void OnGenerateVisualContent(MeshGenerationContext mgc)
    {
        var res = marketManager.resources.Find(r => r.name == selectedResource);
        if (res == null || res.priceHistory.Count < 2) return;

        var painter = mgc.painter2D;
        float width = chartContainer.contentRect.width;
        float height = chartContainer.contentRect.height;

        int maxPoints = 180;
        var data = res.priceHistory.Skip(Mathf.Max(0, res.priceHistory.Count - maxPoints)).ToList();

        float maxPriceData = data.Max();
        float minPriceData = data.Min();
        float padding = (maxPriceData - minPriceData) * 0.1f;
        float maxPrice = maxPriceData + padding;
        float minPrice = minPriceData - padding;
        float priceRange = (maxPrice - minPrice < 0.001f) ? 1f : maxPrice - minPrice;

        DrawGrid(painter, width, height);

        float stepX = width / (maxPoints - 1);

        // 1. Отрисовка свечей
        for (int i = 1; i < data.Count; i++)
        {
            float x = i * stepX;
            float y = height - ((data[i] - minPrice) / priceRange * height);
            float prevY = height - ((data[i - 1] - minPrice) / priceRange * height);

            painter.fillColor = data[i] >= data[i - 1] ? new Color(0f, 0.8f, 0.4f) : new Color(0.9f, 0.2f, 0.3f);

            float rectWidth = Mathf.Max(2f, stepX * 0.7f);
            float rX = x - (rectWidth / 2f);
            float rY = Mathf.Min(y, prevY);
            float rH = Mathf.Abs(y - prevY) + 1f;

            painter.BeginPath();
            painter.MoveTo(new Vector2(rX, rY));
            painter.LineTo(new Vector2(rX + rectWidth, rY));
            painter.LineTo(new Vector2(rX + rectWidth, rY + rH));
            painter.LineTo(new Vector2(rX, rY + rH));
            painter.ClosePath();
            painter.Fill();
        }

        // 2. Линии MA
        DrawSmoothMA(painter, data, 7, colorMA7, minPrice, priceRange, width, height, maxPoints);
        DrawSmoothMA(painter, data, 25, colorMA25, minPrice, priceRange, width, height, maxPoints);
        DrawSmoothMA(painter, data, 99, colorMA99, minPrice, priceRange, width, height, maxPoints);

        // 3. Перекрестие
        if (isHovering && data.Count > 0)
        {
            painter.strokeColor = crosshairColor;
            painter.lineWidth = 1f;

            int hoverIndex = Mathf.Clamp(Mathf.RoundToInt(localMousePos.x / stepX), 0, data.Count - 1);
            float snappedX = hoverIndex * stepX;

            DrawDashedLine(painter, new Vector2(snappedX, 0), new Vector2(snappedX, height), 4f, 4f);
            DrawDashedLine(painter, new Vector2(0, localMousePos.y), new Vector2(width, localMousePos.y), 4f, 4f);

            float normalizedY = 1f - (localMousePos.y / height);
            float priceUnderMouse = minPrice + (normalizedY * priceRange);
        }
    }

    void DrawDashedLine(Painter2D p, Vector2 start, Vector2 end, float dashLen, float gapLen)
    {
        float dist = Vector2.Distance(start, end);
        Vector2 dir = (end - start).normalized;
        float currentDist = 0;
        while (currentDist < dist)
        {
            p.BeginPath();
            p.MoveTo(start + dir * currentDist);
            p.LineTo(start + dir * Mathf.Min(currentDist + dashLen, dist));
            p.Stroke();
            currentDist += dashLen + gapLen;
        }
    }

    void DrawGrid(Painter2D p, float w, float h)
    {
        p.strokeColor = gridColor; p.lineWidth = 1f;
        for (int i = 0; i <= 6; i++) { float x = (w / 6) * i; p.BeginPath(); p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, h)); p.Stroke(); }
        for (int i = 0; i <= 10; i++) { float y = (h / 10) * i; p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(w, y)); p.Stroke(); }
    }

    void DrawSmoothMA(Painter2D p, List<float> data, int period, Color color, float minP, float rangeP, float w, float h, int maxPoints)
    {
        if (data.Count < 2) return; // Рисуем, если есть хоть что-то

        p.strokeColor = color;
        p.lineWidth = 1.5f;
        float stepX = w / (maxPoints - 1);

        List<Vector2> points = new List<Vector2>();

        // Цикл по всем отображаемым точкам
        for (int i = 0; i < data.Count; i++)
        {
            // Вычисляем, сколько точек мы реально можем взять для среднего (минимум между i и периодом)
            int actualPeriod = Mathf.Min(i + 1, period);

            float sum = 0;
            for (int j = 0; j < actualPeriod; j++)
            {
                sum += data[i - j];
            }
            float avg = sum / actualPeriod;

            // Рассчитываем позицию точки
            float x = i * stepX;
            float y = h - ((avg - minP) / rangeP * h);
            points.Add(new Vector2(x, y));
        }

        if (points.Count < 2) return;

        // Отрисовка сглаженной линии
        p.BeginPath();
        p.MoveTo(points[0]);
        for (int i = 0; i < points.Count - 1; i++)
        {
            // Используем квадратичную кривую для более мягкого вида
            var midPoint = (points[i] + points[i + 1]) / 2f;
            p.QuadraticCurveTo(points[i], midPoint);
        }
        // Доводим линию до последней точки
        p.LineTo(points[points.Count - 1]);
        p.Stroke();
    }
}