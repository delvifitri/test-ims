namespace IMSFinance.Services;

public enum DpInputMode
{
    Percentage,
    Nominal
}

public sealed record InstallmentScheduleItem(
    int AngsuranKe,
    decimal AngsuranPerBulan,
    DateOnly TanggalJatuhTempo);

public sealed record CreditCalculationResult(
    decimal Otr,
    decimal DownPaymentNominal,
    decimal DownPaymentPercentage,
    decimal PokokUtang,
    int JangkaWaktuBulan,
    decimal BungaRate,
    decimal BungaPercentage,
    string BungaTierLabel,
    decimal TotalBunga,
    decimal TotalKredit,
    decimal AngsuranPerBulan,
    IReadOnlyList<InstallmentScheduleItem> JadwalAngsuran);

public static class CreditCalculatorService
{
    public static (CreditCalculationResult? Result, string? ErrorMessage) Calculate(
        decimal otr,
        DpInputMode dpMode,
        decimal dpValue,
        int jangkaWaktuBulan,
        DateOnly? tanggalMulai = null)
    {
        if (otr <= 0)
        {
            return (null, "Harga OTR harus lebih besar dari Rp 0.");
        }

        if (jangkaWaktuBulan <= 0)
        {
            return (null, "Jangka waktu harus minimal 1 bulan.");
        }

        decimal dpNominal;
        decimal dpPercentage;

        if (dpMode == DpInputMode.Percentage)
        {
            if (dpValue < 0 || dpValue >= 100)
            {
                return (null, "Down Payment (%) harus berada di antara 0% sampai kurang dari 100%.");
            }

            dpPercentage = dpValue;
            dpNominal = otr * (dpPercentage / 100m);
        }
        else
        {
            if (dpValue < 0 || dpValue >= otr)
            {
                return (null, "Down Payment (Rp) harus minimal Rp 0 dan lebih kecil dari harga OTR.");
            }

            dpNominal = dpValue;
            dpPercentage = (dpNominal / otr) * 100m;
        }

        // Sesuai flowchart IMS Finance:
        // Pokok utang = OTR - DP
        decimal pokokUtang = otr - dpNominal;

        // Penentuan suku bunga berdasarkan jangka waktu (bulan):
        // <= 12 bulan          -> 12%
        // > 12 dan <= 24 bulan -> 14%
        // > 24 bulan           -> 16,5%
        decimal bungaRate;
        decimal bungaPercentage;
        string bungaTierLabel;

        if (jangkaWaktuBulan <= 12)
        {
            bungaRate = 0.12m;
            bungaPercentage = 12m;
            bungaTierLabel = "≤ 12 bulan";
        }
        else if (jangkaWaktuBulan <= 24)
        {
            bungaRate = 0.14m;
            bungaPercentage = 14m;
            bungaTierLabel = "13 – 24 bulan";
        }
        else
        {
            bungaRate = 0.165m;
            bungaPercentage = 16.5m;
            bungaTierLabel = "> 24 bulan";
        }

        // Angsuran per bulan = (pokok utang + (pokok utang * bunga)) / jangka waktu
        decimal totalBunga = pokokUtang * bungaRate * (jangkaWaktuBulan / 12m);   // bunga per tahun
        decimal totalKredit = pokokUtang + totalBunga;
        decimal angsuranPerBulan = Math.Ceiling(totalKredit / jangkaWaktuBulan / 1000m) * 1000m;   // bulatkan ke atas ke ribuan

        DateOnly startDate = tanggalMulai ?? DateOnly.FromDateTime(DateTime.Today).AddMonths(1);
        var jadwal = new List<InstallmentScheduleItem>(jangkaWaktuBulan);
        for (int i = 1; i <= jangkaWaktuBulan; i++)
        {
            jadwal.Add(new InstallmentScheduleItem(
                AngsuranKe: i,
                AngsuranPerBulan: i < jangkaWaktuBulan
                    ? angsuranPerBulan
                    : totalKredit - angsuranPerBulan * (jangkaWaktuBulan - 1),
                TanggalJatuhTempo: startDate.AddMonths(i - 1)));
        }

        var result = new CreditCalculationResult(
            Otr: otr,
            DownPaymentNominal: dpNominal,
            DownPaymentPercentage: dpPercentage,
            PokokUtang: pokokUtang,
            JangkaWaktuBulan: jangkaWaktuBulan,
            BungaRate: bungaRate,
            BungaPercentage: bungaPercentage,
            BungaTierLabel: bungaTierLabel,
            TotalBunga: totalBunga,
            TotalKredit: totalKredit,
            AngsuranPerBulan: angsuranPerBulan,
            JadwalAngsuran: jadwal);

        return (result, null);
    }
}
