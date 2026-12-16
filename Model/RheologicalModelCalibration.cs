using OSDC.DotnetLibraries.Drilling.Rheology;
using System;
using System.Collections.Generic;
using System.Linq;
using NORCE.Drilling.DrillingFluid.ModelShared;
using Rheology = OSDC.DotnetLibraries.Drilling.Rheology;
using CouetteRheometer = NORCE.Drilling.DrillingFluid.ModelShared.CouetteRheometer;

namespace NORCE.Drilling.DrillingFluid.Model
{
    /// <summary>
    /// Corrects the readings of one flow curve table and fits a rheological model to them, with OSDC.DotnetLibraries.Drilling.Rheology.
    /// </summary>
    public static class RheologicalModelCalibration
    {
        /// <summary>
        /// The characteristic shear rate C of a Robertson-Stiff fit relative to the lowest measured shear rate, when the fit gives C = 0 (a
        /// power law). The stored parameters are the yield stress A*C^B and C, which cannot describe C = 0.
        /// </summary>
        private const double SmallestRelativeCharacteristicShearRate = 1e-6;

        /// <summary>
        /// Corrects the readings for the non-Newtonian flow in the gap and at the ends of the bob, and fits the model to the corrected shear rates and
        /// shear stresses at the bob. Readings that cannot be corrected are fitted with their ISO Newtonian shear rates and shear stresses. Readings
        /// without a positive shear rate and shear stress are left out.
        /// </summary>
        /// <param name="measurements">The readings, with all their values filled in by <see cref="RheometerConversions"/>.</param>
        /// <param name="rheometer">The rheometer of the readings. They are not corrected without it.</param>
        /// <param name="model">The model to fit.</param>
        /// <param name="temperature">Temperature of the readings.</param>
        /// <param name="pressure">Pressure of the readings.</param>
        /// <returns>
        /// The fitted parameters. They are null when the model cannot be fitted: too few different shear rates, or stresses that do not
        /// increase with the shear rate.
        /// </returns>
        public static GenericRheologicalModel Calibrate(IEnumerable<RheometerMeasurement>? measurements, CouetteRheometer? rheometer, RheologicalModelsEnum model, double temperature, double pressure)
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
            result.CorrectedFlowCurve = Correct(readings, rheometer);
            double[] shearRates = result.CorrectedFlowCurve?.Select(p => p.ShearRate).ToArray() ?? readings.Select(m => m.IsoNewtonianShearRate).ToArray();
            double[] shearStresses = result.CorrectedFlowCurve?.Select(p => p.ShearStress).ToArray() ?? readings.Select(m => m.IsoNewtonianShearStress).ToArray();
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

        /// <summary>
        /// The corrected flow curve at the bob, or null when the readings cannot be corrected: incomplete rheometer dimensions, less than three
        /// different speeds, or no Herschel-Bulkley law that fits them. The corrections depend on the fluid, and describe it with that law.
        /// </summary>
        private static List<ShearRateAndStress>? Correct(List<RheometerMeasurement> readings, CouetteRheometer? rheometer)
        {
            if (rheometer == null || !IsPositive(rheometer.BobRadius) || !IsPositive(rheometer.Gap) || !IsPositive(rheometer.BobLength) ||
                !(rheometer.NewtonianEndEffectCorrection >= 1.0) || double.IsInfinity(rheometer.NewtonianEndEffectCorrection) ||
                readings.Any(m => !IsPositive(m.RotationalSpeed) || !IsPositive(m.Torque)) ||
                readings.Select(m => m.RotationalSpeed).Distinct().Count() < 3)
            {
                return null;
            }
            Rheology.CorrectedRheogram? corrected = RheometerCorrection.Correct(
                new Rheology.CouetteRheometer(rheometer.BobRadius, rheometer.BobRadius + rheometer.Gap, rheometer.BobLength, rheometer.NewtonianEndEffectCorrection - 1.0),
                readings.Select(m => 2.0 * Math.PI * m.RotationalSpeed).ToArray(),
                readings.Select(m => m.Torque).ToArray());
            if (corrected == null || !corrected.Fit.Converged)
            {
                return null;
            }
            return corrected.ShearRates.Zip(corrected.ShearStresses, (rate, stress) => new ShearRateAndStress { ShearRate = rate, ShearStress = stress }).ToList();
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
