using LEHA.Guard.Core.Models;

namespace LEHA.Guard.App.Services;

public static class Loc
{
    public static AppLanguage Current { get; private set; } = AppLanguage.English;
    public static event Action<AppLanguage>? LanguageChanged;

    public static void SetLanguage(AppLanguage lang)
    {
        if (Current == lang) return;
        Current = lang;
        LanguageChanged?.Invoke(lang);
    }

    public static string T(string key)
    {
        var dict = Current == AppLanguage.Vietnamese ? Vi : En;
        return dict.TryGetValue(key, out string? val) ? val : (En.TryGetValue(key, out string? fb) ? fb : key);
    }

    private static readonly Dictionary<string, string> En = new()
    {
        ["NavOverview"] = "Overview",
        ["NavHistory"] = "History",
        ["NavSettings"] = "Settings",
        ["NavAbout"] = "About",
        ["HeroStandby"] = "STANDBY",
        ["HeroReady"] = "Workstation Ready for Protection",
        ["HeroSubline"] = "Workload-Safe • Background AI, automation, and network sessions stay uninterrupted.",
        ["BtnEnable"] = "ENABLE PROTECTION",
        ["BtnProtected"] = "PROTECTED",
        ["BtnStopAwake"] = "STOP AWAKE MODE",
        ["StateProtected"] = "PROTECTED",
        ["HeadlineProtected"] = "Workstation Shield Active",
        ["StateArming"] = "ARMING",
        ["HeadlineArming"] = "Grace Period Active",
        ["StateAwake"] = "AWAKE",
        ["HeadlineAwake"] = "Keep-Awake Active (Desktop Usable)",
        ["StateDisplayOff"] = "DISPLAY OFF",
        ["HeadlineDisplayOff"] = "Dark Mode Active",
        ["NoEventsYet"] = "No intrusion events recorded yet.",
        ["TrayEnable"] = "Enable Protection",
        ["TrayAwake"] = "Awake Mode",
        ["TrayDark"] = "Display Off (Dark Mode)",
        ["TrayOpen"] = "Open Dashboard",
        ["TrayHistory"] = "Evidence History",
        ["TraySettings"] = "Settings",
        ["TrayExit"] = "Exit LEHA Guard",
        ["PrivacyTitle"] = "WORKSTATION OWNER PRIVACY NOTICE",
        ["PrivacyHeadline"] = "LEHA Guard First-Run Confirmation",
        ["PrivacyBody1"] = "LEHA Guard is engineered strictly to protect your own Windows workstation while long-running workloads stay active. When an unauthorized physical interaction occurs during a protected session, LEHA Guard can capture local webcam photos, video clips, or fallback desktop screenshots and optionally dispatch alerts to your configured Telegram or HTTPS endpoint.",
        ["PrivacyBody2"] = "All evidence and settings remain local on your machine. LEHA Guard contains zero telemetry, zero advertising, and zero third-party analytics. Windows camera privacy indicators and OS policies are always respected.",
        ["PrivacyCheck"] = "I am the authorized owner of this workstation and consent to local intrusion capture.",
        ["PrivacyExit"] = "Exit",
        ["PrivacyConfirm"] = "Confirm & Continue",
    };

    private static readonly Dictionary<string, string> Vi = new()
    {
        ["NavOverview"] = "Tổng quan",
        ["NavHistory"] = "Lịch sử",
        ["NavSettings"] = "Cài đặt",
        ["NavAbout"] = "Giới thiệu",
        ["HeroStandby"] = "SẴN SÀNG",
        ["HeroReady"] = "Máy trạm sẵn sàng được bảo vệ",
        ["HeroSubline"] = "An toàn tác vụ • AI, trình duyệt tự động và tiến trình nền chạy liên tục không gián đoạn.",
        ["BtnEnable"] = "BẬT BẢO VỆ",
        ["BtnProtected"] = "ĐANG BẢO VỆ",
        ["BtnStopAwake"] = "DỪNG CHẾ ĐỘ THỨC",
        ["StateProtected"] = "ĐANG BẢO VỆ",
        ["HeadlineProtected"] = "Lá chắn máy trạm đang hoạt động",
        ["StateArming"] = "ĐANG KÍCH HOẠT",
        ["HeadlineArming"] = "Thời gian trễ rời bàn",
        ["StateAwake"] = "GIỮ THỨC",
        ["HeadlineAwake"] = "Đang giữ thức (Màn hình dùng bình thường)",
        ["StateDisplayOff"] = "TẮT MÀN HÌNH",
        ["HeadlineDisplayOff"] = "Chế độ Tối đang hoạt động",
        ["NoEventsYet"] = "Chưa có sự kiện xâm nhập nào được ghi nhận.",
        ["TrayEnable"] = "Bật Bảo vệ (Guard Mode)",
        ["TrayAwake"] = "Chế độ Giữ thức (Awake)",
        ["TrayDark"] = "Tắt màn hình (Dark Mode)",
        ["TrayOpen"] = "Mở bảng điều khiển",
        ["TrayHistory"] = "Lịch sử bằng chứng",
        ["TraySettings"] = "Cài đặt",
        ["TrayExit"] = "Thoát LEHA Guard",
        ["PrivacyTitle"] = "THÔNG BÁO QUYỀN RIÊNG TƯ CHỦ MÁY",
        ["PrivacyHeadline"] = "Xác nhận lần chạy đầu LEHA Guard",
        ["PrivacyBody1"] = "LEHA Guard được thiết kế dành riêng cho chủ sở hữu máy trạm Windows nhằm bảo vệ máy trong khi các tác vụ dài hạn vẫn hoạt động. Khi có tương tác vật lý trái phép trong phiên bảo vệ, ứng dụng có thể chụp ảnh webcam, quay video hoặc chụp ảnh màn hình dự phòng và tùy chọn gửi cảnh báo qua Telegram hoặc HTTPS webhook của bạn.",
        ["PrivacyBody2"] = "Mọi bằng chứng và cài đặt đều lưu cục bộ trên máy của bạn. LEHA Guard hoàn toàn không thu thập dữ liệu, không quảng cáo và không tích hợp bên thứ ba. Đèn báo và chính sách quyền riêng tư camera của Windows luôn được tôn trọng.",
        ["PrivacyCheck"] = "Tôi là chủ sở hữu hợp pháp của máy trạm này và đồng ý kích hoạt ghi nhận xâm nhập cục bộ.",
        ["PrivacyExit"] = "Thoát",
        ["PrivacyConfirm"] = "Xác nhận & Tiếp tục",
    };
}
