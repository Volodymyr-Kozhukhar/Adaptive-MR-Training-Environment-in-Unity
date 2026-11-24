using System;

namespace Assets.Scripts
{
    public class HazardDescriptionAndRisk
    {
        public String description { get; }
        public RiskLevel expectedRisk { get; }

        public HazardDescriptionAndRisk(String HazardDescrioption, RiskLevel HazardRiskLevel){
            description = HazardDescrioption;
            expectedRisk = HazardRiskLevel;
        }
    }
}
