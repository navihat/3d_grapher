using System;
using System.Globalization;
using UnityEngine;

namespace Grapher.Tracking.Calibration
{
    /// <summary>
    /// Lưu, đọc và tự động hủy cấu hình tinh chỉnh runtime trong PlayerPrefs theo từng targetId.
    /// Kèm chữ ký cấu hình mặc định (defaultSignature) để tránh dùng nhầm offset cũ khi cập nhật APK mới.
    /// </summary>
    public static class CalibrationPersistence
    {
        private const string KeyPrefix = "Grapher_Calib_";

        /// <summary>
        /// Tạo chữ ký chuẩn hóa cho bộ thông số mặc định (offset và scale).
        /// </summary>
        public static string ComputeDefaultSignature(Vector2 defaultOffset, float defaultScale)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:F5}|{1:F5}|{2:F5}",
                defaultOffset.x,
                defaultOffset.y,
                defaultScale);
        }

        /// <summary>
        /// Kiểm tra xem targetId đã có dữ liệu hiệu chuẩn lưu cục bộ hay chưa.
        /// </summary>
        public static bool HasSavedData(string targetId)
        {
            if (string.IsNullOrWhiteSpace(targetId))
            {
                return false;
            }

            return PlayerPrefs.GetInt(BuildKey(targetId, "HasData"), 0) == 1;
        }

        /// <summary>
        /// Lưu offset và scale tinh chỉnh kèm chữ ký mặc định hiện tại.
        /// </summary>
        public static void Save(string targetId, Vector2 offset, float scale, string defaultSignature)
        {
            if (string.IsNullOrWhiteSpace(targetId))
            {
                return;
            }

            PlayerPrefs.SetFloat(BuildKey(targetId, "OffsetX"), offset.x);
            PlayerPrefs.SetFloat(BuildKey(targetId, "OffsetZ"), offset.y);
            PlayerPrefs.SetFloat(BuildKey(targetId, "Scale"), scale);
            PlayerPrefs.SetString(BuildKey(targetId, "DefaultSig"), defaultSignature ?? string.Empty);
            PlayerPrefs.SetInt(BuildKey(targetId, "HasData"), 1);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Nạp lại hiệu chuẩn đã lưu nếu chữ ký mặc định khớp với bản hiện tại.
        /// Nếu chữ ký khác (APK mới đã đổi mặc định), tự động xóa dữ liệu cũ và trả về false.
        /// </summary>
        public static bool TryLoad(string targetId, string expectedDefaultSignature, out Vector2 offset, out float scale)
        {
            offset = Vector2.zero;
            scale = 0.01f;

            if (!HasSavedData(targetId))
            {
                return false;
            }

            var savedSignature = PlayerPrefs.GetString(BuildKey(targetId, "DefaultSig"), string.Empty);
            if (!string.Equals(savedSignature, expectedDefaultSignature ?? string.Empty, StringComparison.Ordinal))
            {
                Clear(targetId);
                return false;
            }

            var offsetX = PlayerPrefs.GetFloat(BuildKey(targetId, "OffsetX"), 0f);
            var offsetZ = PlayerPrefs.GetFloat(BuildKey(targetId, "OffsetZ"), 0f);
            var savedScale = PlayerPrefs.GetFloat(BuildKey(targetId, "Scale"), 0.01f);

            if (!IsFinite(offsetX) || !IsFinite(offsetZ) || !IsFinite(savedScale) || savedScale <= 0f)
            {
                Clear(targetId);
                return false;
            }

            offset = new Vector2(offsetX, offsetZ);
            scale = savedScale;
            return true;
        }

        /// <summary>
        /// Xóa toàn bộ khóa hiệu chuẩn đã lưu của targetId.
        /// </summary>
        public static void Clear(string targetId)
        {
            if (string.IsNullOrWhiteSpace(targetId))
            {
                return;
            }

            PlayerPrefs.DeleteKey(BuildKey(targetId, "OffsetX"));
            PlayerPrefs.DeleteKey(BuildKey(targetId, "OffsetZ"));
            PlayerPrefs.DeleteKey(BuildKey(targetId, "Scale"));
            PlayerPrefs.DeleteKey(BuildKey(targetId, "DefaultSig"));
            PlayerPrefs.DeleteKey(BuildKey(targetId, "HasData"));
            PlayerPrefs.Save();
        }

        private static string BuildKey(string targetId, string suffix)
        {
            return KeyPrefix + targetId.Trim() + "_" + suffix;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
