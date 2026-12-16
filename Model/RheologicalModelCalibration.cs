using OSDC.DotnetLibraries.Drilling.Rheology;
using System;
using System.Collections.Generic;
using System.Linq;
using NORCE.Drilling.DrillingFluid.ModelShared;

namespace NORCE.Drilling.DrillingFluid.Model
{
    /// <summary>
    /// Fits a rheological model to the readings of one flow curve table, with the least-squares fits of OSDC.DotnetLibraries.Drilling.Rheology.
    /// </summary>
    public static class RheologicalModelCalibration
    {
        /// <summary>
        /// The characteristic shear rate C of a Robertson-Stiff fit relative to the lowest measured shear rate, when the fit gives C = 0 (a
        /// power law). The stored parameters are the yield stress A*C^B and C, which cannot describe C = 0.
        /// </summary>
        private const double SmallestRelativeCharacteristicShearRate = 1e-6;

        /// <summary>
        /// Fits the model to the ISO Newtonian shear rates and shear stresses. Readings without a positive shear rate and shear stress are left out.
        /// </summary>
        /// <returns>
        /// The fitted parameters. They are null when the model cannot be fitted: too few different shear rates, or stresses that do not
        /// increase with the shear rate.
        /// </returns>
        public static GenericRheologicalModel Calibrate(IEnumerable<RheometerMeasurement>? measurements, RheologicalModelsEnum model, double temperature, double pressure)
        {
            GenericRheologicalModel result = new GenericRheologicalModel
            {
                RheologicalModelUsed = model,
                Temperature = temperature,
                Pressure = pressure
            };
            List<RheometerMeasurement> readings = (measurements ?? Enumerable.Empty<RheometerMeasurement>())
                .Where(m => m != null && IsPositive(m.IsoNewtonianShearRate) && IsPositive(m.IsoNewtonianShearStress))
                .ToList();
            double[] shearRates = readings.Select(m => m.IsoNewtonianShearRate).ToArray();
            double[] shearStresses = readings.Select(m => m.IsoNewtonianShearStress).ToArray();
            if (shearRates.Distinct().Count() < NumberOfParameters(model))
            {
                return result;
            }
            switch (Fit(model, shearRates, shearStresses))
            {
                case PowerLaw law:
                    result.PowerLawViscosityInfty = law.Consistency;
                    result.PowerLawConsistencyIndex = law.FlowBehaviourIndex;
                    break;
                case BinghamPlasticLaw law:
                    result.BinghamViscosityInfty = law.Consistency;
                    result.BinghamYieldStress = law.YieldStress;
                    break;
                case HerschelBulkleyLaw law:
                    result.HerschelBulkleyViscosityInfty = law.Consistency;
                    result.HerschelBulkleyYieldStress = law.YieldStress;
                    result.HerschelBulkleyConsistencyIndex = law.FlowBehaviourIndex;
                    break;
                case QuemadaLaw law:
                    result.QuemadaViscosityInfty = law.InfiniteShearViscosity;
                    result.QuemadaCharacteristicShearRate = law.CharacteristicShearRate;
                    result.QuemadaConsistencyIndex = law.Exponent;
                    result.QuemadaXi = law.Chi;
                    break;
                case RobertsonStiffLaw law:
                    double characteristicShearRate = Math.Max(law.C, SmallestRelativeCharacteristicShearRate * shearRates.Min());
                    result.RobertsonStiffYieldStress = law.A * Math.Pow(characteristicShearRate, law.B);
                    result.RobertsonStiffCharacteristicShearRate = characteristicShearRate;
                    result.RobertsonStiffConsistencyIndex = law.B;
                    break;
            }
            return result;
        }

        private static IRheologicalLaw? Fit(RheologicalModelsEnum model, double[] shearRates, double[] shearStresses)
        {
            switch (model)
            {
                case RheologicalModelsEnum.PowerLaw:
                    return RheogramFitting.FitPowerLaw(shearRates, shearStresses)?.Law;
                case RheologicalModelsEnum.Bingham:
                    return HasRisingTrend(shearRates, shearStresses) ? RheogramFitting.FitBingham(shearRates, shearStresses).Law : null;
                case RheologicalModelsEnum.HerschelBulkley:
                    return RheogramFitting.FitHerschelBulkley(shearRates, shearStresses)?.Law;
                case RheologicalModelsEnum.Quemada:
                    return RheogramFitting.FitQuemada(shearRates, shearStresses)?.Law;
                case RheologicalModelsEnum.RobertsonStiff:
                    return RheogramFitting.FitRobertsonStiff(shearRates, shearStresses)?.Law;
                default:
                    return null;
            }
        }

        private static int NumberOfParameters(RheologicalModelsEnum model)
        {
            switch (model)
            {
                case RheologicalModelsEnum.PowerLaw:
                case RheologicalModelsEnum.Bingham:
                    return 2;
                case RheologicalModelsEnum.HerschelBulkley:
                case RheologicalModelsEnum.RobertsonStiff:
                    return 3;
                case RheologicalModelsEnum.Quemada:
                    return 4;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// True when the regression line has a positive slope. FitBingham throws when it does not.
        /// </summary>
        private static bool HasRisingTrend(double[] shearRates, double[] shearStresses)
        {
            double meanRate = shearRates.Average();
            double meanStress = shearStresses.Average();
            return shearRates.Zip(shearStresses, (rate, stress) => (rate - meanRate) * (stress - meanStress)).Sum() > 0.0;
        }

        private static bool IsPositive(double value)
        {
            return value > 0.0 && !double.IsInfinity(value);
        }
    }
}
