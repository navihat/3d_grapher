using System;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class ARMathUIController : MonoBehaviour
{
    [Header("Axis Icons (Optional)")]
    [SerializeField] private Sprite oxSprite;
    [SerializeField] private Sprite oySprite;

    public event Action OnStartScanClicked;
    public event Action<bool> OnAxisConfirmed; // true = Ox, false = Oy
    public event Action<int> OnViewModeChanged; // 0 = Miền, 1 = Khối, 2 = Lát cắt / Đĩa
    public event Action<int> OnDiskCountChanged;
    public event Action OnSetupIntegralClicked;

    private VisualElement _root;
    private VisualElement _topBar;
    private Label _headerTitle;
    private Button _headerActionBtn;
    private VisualElement _scanHintPill;

    private VisualElement _step1Panel;
    private VisualElement _step2Panel;
    private VisualElement _step3Panel;

    private VisualElement _cardOx;
    private VisualElement _cardOy;
    private bool _isOxSelected = true;

    private Button _tabMien;
    private Button _tabKhoi;
    private Button _tabLatCat;

    private SliderInt _diskSlider;
    private Label _diskCountLabel;

    private void OnEnable()
    {
        var uiDoc = GetComponent<UIDocument>();
        _root = uiDoc.rootVisualElement;

        BindElements();
        ApplyAndroidSafeArea();
        RegisterCallbacks();
        GoToStep(1);
    }

    private void BindElements()
    {
        _topBar = _root.Q<VisualElement>("top-bar");
        _headerTitle = _root.Q<Label>("header-title");
        _headerActionBtn = _root.Q<Button>("header-action-btn");
        _scanHintPill = _root.Q<VisualElement>("scan-hint-pill");

        _step1Panel = _root.Q<VisualElement>("step-1-panel");
        _step2Panel = _root.Q<VisualElement>("step-2-panel");
        _step3Panel = _root.Q<VisualElement>("step-3-panel");

        _cardOx = _root.Q<VisualElement>("card-ox");
        _cardOy = _root.Q<VisualElement>("card-oy");

        if (oxSprite != null)
            _root.Q<VisualElement>("icon-ox").style.backgroundImage = new StyleBackground(oxSprite);
        if (oySprite != null)
            _root.Q<VisualElement>("icon-oy").style.backgroundImage = new StyleBackground(oySprite);

        _tabMien = _root.Q<Button>("tab-mien");
        _tabKhoi = _root.Q<Button>("tab-khoi");
        _tabLatCat = _root.Q<Button>("tab-latcat");

        _diskSlider = _root.Q<SliderInt>("disk-slider");
        _diskCountLabel = _root.Q<Label>("disk-count-label");
    }

    private void RegisterCallbacks()
    {
        // Step 1 -> Step 2
        _root.Q<Button>("btn-start-scan").clicked += () =>
        {
            OnStartScanClicked?.Invoke();
            GoToStep(2);
        };

        // Step 2: Axis selection
        _cardOx.RegisterCallback<ClickEvent>(_ => SelectAxis(true));
        _cardOy.RegisterCallback<ClickEvent>(_ => SelectAxis(false));

        // Step 2 -> Step 3
        _root.Q<Button>("btn-continue").clicked += () =>
        {
            OnAxisConfirmed?.Invoke(_isOxSelected);
            GoToStep(3);
        };

        // Step 3: Segmented Tabs
        _tabMien.clicked += () => SelectTab(0);
        _tabKhoi.clicked += () => SelectTab(1);
        _tabLatCat.clicked += () => SelectTab(2);

        // Step 3: Slider & Stepper
        _diskSlider.RegisterValueChangedCallback(evt => UpdateDiskCount(evt.newValue));

        _root.Q<Button>("btn-minus").clicked += () =>
        {
            _diskSlider.value = Mathf.Max(_diskSlider.lowValue, _diskSlider.value - 1);
        };

        _root.Q<Button>("btn-plus").clicked += () =>
        {
            _diskSlider.value = Mathf.Min(_diskSlider.highValue, _diskSlider.value + 1);
        };

        _root.Q<Button>("btn-integral").clicked += () => OnSetupIntegralClicked?.Invoke();
    }

    public void GoToStep(int step)
    {
        _step1Panel.EnableInClassList("hidden", step != 1);
        _step2Panel.EnableInClassList("hidden", step != 2);
        _step3Panel.EnableInClassList("hidden", step != 3);
        _scanHintPill.EnableInClassList("hidden", step != 1);

        switch (step)
        {
            case 1:
                _headerTitle.text = "1 • Quét phiếu";
                _headerActionBtn.style.display = DisplayStyle.None;
                break;
            case 2:
                _headerTitle.text = "2 • Đồ thị & Chọn trục";
                _headerActionBtn.text = "⚙";
                _headerActionBtn.style.display = DisplayStyle.Flex;
                break;
            case 3:
                _headerTitle.text = "3 • Khối AR & Lát cắt (đĩa)";
                _headerActionBtn.text = "≡";
                _headerActionBtn.style.display = DisplayStyle.Flex;
                break;
        }
    }

    private void SelectAxis(bool isOx)
    {
        _isOxSelected = isOx;
        _cardOx.EnableInClassList("axis-card--selected", isOx);
        _cardOy.EnableInClassList("axis-card--selected", !isOx);
    }

    private void SelectTab(int index)
    {
        _tabMien.EnableInClassList("segment-btn--active", index == 0);
        _tabKhoi.EnableInClassList("segment-btn--active", index == 1);
        _tabLatCat.EnableInClassList("segment-btn--active", index == 2);
        OnViewModeChanged?.Invoke(index);
    }

    private void UpdateDiskCount(int count)
    {
        _diskCountLabel.text = $"Số đĩa: n = {count}";
        OnDiskCountChanged?.Invoke(count);
    }

    private void ApplyAndroidSafeArea()
    {
        float topInset = Screen.height - Screen.safeArea.yMax;
        if (topInset > 0)
        {
            float scaleFactor = 2400f / Screen.height;
            _topBar.style.paddingTop = 40f + (topInset * scaleFactor);
        }
    }
}