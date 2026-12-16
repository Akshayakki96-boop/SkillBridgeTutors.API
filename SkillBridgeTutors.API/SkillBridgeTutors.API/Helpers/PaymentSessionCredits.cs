using SkillBridgeTutors.API.Models;

namespace SkillBridgeTutors.API.Helpers
{
    public static class PaymentSessionCredits
    {
        public static int ForAmount(decimal amount, bool firstSessionPackage) => amount switch
        {
            64m or 96m or 168m => 12,
            192m => firstSessionPackage ? 36 : 24,
            _ => 0
        };

        public static int ForCompletedPayments(IEnumerable<Payment> payments)
        {
            var firstSessionPackage = true;
            var sessions = 0;

            foreach (var payment in payments
                .OrderBy(p => p.CompletedAt ?? p.CreatedAt)
                .ThenBy(p => p.Id))
            {
                var packageAmount = IsSessionPackage(payment.Amount);
                sessions += ForAmount(payment.Amount, firstSessionPackage);
                if (packageAmount)
                    firstSessionPackage = false;
            }

            return sessions;
        }

        private static bool IsSessionPackage(decimal amount) =>
            amount == 64m || amount == 96m || amount == 168m || amount == 192m;
    }
}
