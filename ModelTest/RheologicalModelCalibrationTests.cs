using NORCE.Drilling.DrillingFluid.Model;
using NORCE.Drilling.DrillingFluid.ModelShared;

namespace NORCE.Drilling.DrillingFluid.ModelTest
{
    public class RheologicalModelCalibrationTests
    {
        // ISO Newtonian shear rates of a Fann 35 R1B1 at 3, 6, 100, 200, 300 and 600 rpm [1/s]
        private static readonly double[] ShearRates = { 4.79, 9.59, 159.8, 319.6, 479.4, 958.8 };

        private static List<RheometerMeasurement> Measurements(Func<double, double> shearStress) =>
            ShearRates.Select(rate => new RheometerMeasurement { IsoNewtonianShearRate = rate, IsoNewtonianShearStress = shearStress(rate) }).ToList();

        private static GenericRheologicalModel Calibrate(RheologicalModelsEnum model, Func<double, double> shearStress) =>
            RheologicalModelCalibration.Calibrate(Measurements(shearStress), null, model, 323.15, 1e5);

        private static double? MainParameter(GenericRheologicalModel fit) =>
            fit.PowerLawViscosityInfty ?? fit.BinghamViscosityInfty ?? fit.HerschelBulkleyViscosityInfty ?? fit.QuemadaViscosityInfty ?? fit.RobertsonStiffYieldStress;

        // yield stress and consistency above and below 1
        [TestCase(5.0, 0.3, 0.65)]
        [TestCase(12.0, 1.5, 0.45)]
        [TestCase(0.5, 0.05, 0.9)]
        public void HerschelBulkleyParametersAreRecovered(double yieldStress, double consistency, double exponent)
        {
            GenericRheologicalModel fit = Calibrate(RheologicalModelsEnum.HerschelBulkley, rate => yieldStress + consistency * Math.Pow(rate, exponent));
            Assert.That(fit.HerschelBulkleyYieldStress, Is.EqualTo(yieldStress).Within(0.001).Percent);
            Assert.That(fit.HerschelBulkleyViscosityInfty, Is.EqualTo(consistency).Within(0.001).Percent);
            Assert.That(fit.HerschelBulkleyConsistencyIndex, Is.EqualTo(exponent).Within(0.001).Percent);
            Assert.That(fit.RheologicalModelUsed, Is.EqualTo(RheologicalModelsEnum.HerschelBulkley));
            Assert.That(fit.Temperature, Is.EqualTo(323.15));
            Assert.That(fit.Pressure, Is.EqualTo(1e5));
        }

        [Test]
        public void BinghamParametersAreRecovered()
        {
            GenericRheologicalModel fit = Calibrate(RheologicalModelsEnum.Bingham, rate => 8.0 + 0.03 * rate);
            Assert.That(fit.BinghamYieldStress, Is.EqualTo(8.0).Within(0.001).Percent);
            Assert.That(fit.BinghamViscosityInfty, Is.EqualTo(0.03).Within(0.001).Percent);
        }

        [TestCase(2.0, 0.4)]
        [TestCase(0.001, 1.2)]
        public void PowerLawParametersAreRecovered(double consistency, double exponent)
        {
            GenericRheologicalModel fit = Calibrate(RheologicalModelsEnum.PowerLaw, rate => consistency * Math.Pow(rate, exponent));
            Assert.That(fit.PowerLawViscosityInfty, Is.EqualTo(consistency).Within(0.001).Percent);
            Assert.That(fit.PowerLawConsistencyIndex, Is.EqualTo(exponent).Within(0.001).Percent);
        }

        [Test]
        public void RobertsonStiffParametersAreRecovered()
        {
            GenericRheologicalModel fit = Calibrate(RheologicalModelsEnum.RobertsonStiff, rate => 3.0 * Math.Pow(1.0 + rate / 20.0, 0.6));
            Assert.That(fit.RobertsonStiffYieldStress, Is.EqualTo(3.0).Within(0.1).Percent);
            Assert.That(fit.RobertsonStiffCharacteristicShearRate, Is.EqualTo(20.0).Within(0.1).Percent);
            Assert.That(fit.RobertsonStiffConsistencyIndex, Is.EqualTo(0.6).Within(0.1).Percent);
        }

        [Test]
        public void RobertsonStiffParametersDescribeAPowerLaw()
        {
            GenericRheologicalModel fit = Calibrate(RheologicalModelsEnum.RobertsonStiff, rate => 0.5 * Math.Pow(rate, 0.6));
            Assert.That(fit.RobertsonStiffCharacteristicShearRate, Is.GreaterThan(0.0));
            foreach (double rate in ShearRates)
            {
                double stress = fit.RobertsonStiffYieldStress!.Value
                    * Math.Pow(1.0 + rate / fit.RobertsonStiffCharacteristicShearRate!.Value, fit.RobertsonStiffConsistencyIndex!.Value);
                Assert.That(stress, Is.EqualTo(0.5 * Math.Pow(rate, 0.6)).Within(0.01).Percent);
            }
        }

        /// <summary>
        /// The stress is the viscosity times the shear rate. The parameters can trade off against each other, so the curve is compared.
        /// </summary>
        [Test]
        public void QuemadaCurveIsRecovered()
        {
            static double ShearStress(double rate, double viscosity, double characteristicRate, double exponent, double xi)
            {
                double x = Math.Pow(rate / characteristicRate, exponent);
                return viscosity * rate * Math.Pow((1.0 + x) / (xi + x), 2.0);
            }

            GenericRheologicalModel fit = Calibrate(RheologicalModelsEnum.Quemada, rate => ShearStress(rate, 0.02, 50.0, 0.5, 0.1));
            foreach (double rate in ShearRates)
            {
                double stress = ShearStress(rate, fit.QuemadaViscosityInfty!.Value, fit.QuemadaCharacteristicShearRate!.Value,
                    fit.QuemadaConsistencyIndex!.Value, fit.QuemadaXi!.Value);
                Assert.That(stress, Is.EqualTo(ShearStress(rate, 0.02, 50.0, 0.5, 0.1)).Within(0.1).Percent);
            }
        }

        [TestCase(RheologicalModelsEnum.PowerLaw, 2)]
        [TestCase(RheologicalModelsEnum.Bingham, 2)]
        [TestCase(RheologicalModelsEnum.HerschelBulkley, 3)]
        [TestCase(RheologicalModelsEnum.RobertsonStiff, 3)]
        [TestCase(RheologicalModelsEnum.Quemada, 4)]
        public void TooFewReadingsGiveNoParameters(RheologicalModelsEnum model, int needed)
        {
            List<RheometerMeasurement> measurements = Measurements(rate => 5.0 + 0.3 * Math.Pow(rate, 0.65));
            Assert.That(MainParameter(RheologicalModelCalibration.Calibrate(measurements.Take(needed), null, model, 0.0, 0.0)), Is.Not.Null);
            // a repeated reading and a row that is not filled in do not count
            IEnumerable<RheometerMeasurement> tooFew = measurements.Take(needed - 1).Append(measurements[0]).Append(new RheometerMeasurement());
            GenericRheologicalModel fit = RheologicalModelCalibration.Calibrate(tooFew, null, model, 323.15, 1e5);
            Assert.That(MainParameter(fit), Is.Null);
            Assert.That(fit.RheologicalModelUsed, Is.EqualTo(model));
            Assert.That(MainParameter(RheologicalModelCalibration.Calibrate(null, null, model, 0.0, 0.0)), Is.Null);
        }

        [TestCase(RheologicalModelsEnum.PowerLaw)]
        [TestCase(RheologicalModelsEnum.Bingham)]
        [TestCase(RheologicalModelsEnum.HerschelBulkley)]
        [TestCase(RheologicalModelsEnum.RobertsonStiff)]
        [TestCase(RheologicalModelsEnum.Quemada)]
        public void FallingStressesDoNotThrow(RheologicalModelsEnum model)
        {
            Assert.DoesNotThrow(() => Calibrate(model, rate => 20.0 - 0.01 * rate));
            Assert.That(Calibrate(RheologicalModelsEnum.Bingham, rate => 20.0 - 0.01 * rate).BinghamYieldStress, Is.Null);
        }

        /// <summary>
        /// The same Newtonian fluid must give the same ISO values, and so the same fit, whichever shear rate the user enters.
        /// </summary>
        [Test]
        public void ShearRateConversionsAgree()
        {
            var rheometer = FannR1B1();
            FlowCurveTable Table(MeasurementTypesShearRate reference, RheometerMeasurement measurement) => new()
            {
                ShearRateReference = reference,
                ShearStressReference = MeasurementTypesShearStress.BobNewtonianShearStress,
                RheometerMeasurements = new List<RheometerMeasurement> { measurement }
            };

            var conversions = new RheometerConversions(rheometer);
            var rotation = new RheometerMeasurement { RotationalSpeed = 10.0, BobNewtonianShearStress = 12.0 };
            conversions.FillTableFromInputs(Table(MeasurementTypesShearRate.Rotation, rotation));
            var bob = new RheometerMeasurement { BobNewtonianShearRate = rotation.BobNewtonianShearRate, BobNewtonianShearStress = 12.0 };
            conversions.FillTableFromInputs(Table(MeasurementTypesShearRate.BobNewtonianShearRate, bob));
            var iso = new RheometerMeasurement { IsoNewtonianShearRate = rotation.IsoNewtonianShearRate, BobNewtonianShearStress = 12.0 };
            conversions.FillTableFromInputs(Table(MeasurementTypesShearRate.IsoNewtonianShearRate, iso));

            Assert.That(bob.RotationalSpeed, Is.EqualTo(10.0).Within(1e-9));
            Assert.That(bob.IsoNewtonianShearRate, Is.EqualTo(rotation.IsoNewtonianShearRate).Within(1e-9));
            Assert.That(iso.RotationalSpeed, Is.EqualTo(10.0).Within(1e-9));
            Assert.That(iso.BobNewtonianShearRate, Is.EqualTo(rotation.BobNewtonianShearRate).Within(1e-9));
            // the viscosity of a Newtonian fluid is the same at the bob and in the middle of the gap
            Assert.That(bob.IsoNewtonianShearStress / bob.IsoNewtonianShearRate, Is.EqualTo(bob.BobNewtonianShearStress / bob.BobNewtonianShearRate).Within(1e-12));
        }

        private static CouetteRheometer FannR1B1() => new() { BobRadius = 0.017245, Gap = 0.00117, BobLength = 0.0381, NewtonianEndEffectCorrection = 1.064 };

        // a mud with yield stress 5 Pa, K = 0.3 Pa.s^n and n = 0.65 in a Fann 35 R1B1: shear rates [1/s] and shear stresses [Pa] at the bob, calculated
        // separately by numerical integration of the flow in the gap
        private static readonly double[] MudSpeeds = { 3, 6, 100, 200, 300, 600 };
        private static readonly double[] MudShearRates = { 8.48, 14.58, 186.63, 365.65, 543.84, 1076.56 };
        private static readonly double[] MudShearStresses = { 6.20, 6.71, 13.98, 18.90, 23.00, 33.05 };

        /// <summary>
        /// The torque on the bob, with the end effect of Lac and Parry (2017) for R1B1
        /// </summary>
        private static double MudTorque(int i)
        {
            double binghamNumber = 5.0 / (0.3 * Math.Pow(MudSpeeds[i] * Math.PI / 30.0, 0.65));
            double endEffect = 0.2693 + (0.2693 * Math.Exp(-1.007 * 0.65) - 0.2693) /
                (1.0 + Math.Pow(binghamNumber / Math.Pow(2.12 * 0.65 * 0.65 + 0.9136, 2.0), 1.195));
            return MudShearStresses[i] * 2.0 * Math.PI * 0.017245 * 0.017245 * 0.0381 * (1.0 + endEffect);
        }

        /// <summary>
        /// The readings with their values filled in from the rotational speed and either the torque or the shear stress that the user enters
        /// </summary>
        private static List<RheometerMeasurement> MudReadings(CouetteRheometer rheometer, MeasurementTypesShearStress stressReference = MeasurementTypesShearStress.Torque)
        {
            FlowCurveTable Fill(List<RheometerMeasurement> measurements, MeasurementTypesShearStress reference)
            {
                var table = new FlowCurveTable { ShearRateReference = MeasurementTypesShearRate.Rotation, ShearStressReference = reference, RheometerMeasurements = measurements };
                new RheometerConversions(rheometer).FillTableFromInputs(table);
                return table;
            }

            List<RheometerMeasurement> readings = Fill(Enumerable.Range(0, MudSpeeds.Length)
                .Select(i => new RheometerMeasurement { RotationalSpeed = MudSpeeds[i] / 60.0, Torque = MudTorque(i) }).ToList(), MeasurementTypesShearStress.Torque).RheometerMeasurements;
            if (stressReference == MeasurementTypesShearStress.Torque)
            {
                return readings;
            }
            return Fill(readings.Select(m => new RheometerMeasurement
            {
                RotationalSpeed = m.RotationalSpeed,
                IsoNewtonianShearStress = stressReference == MeasurementTypesShearStress.IsoNewtonianShearStress ? m.IsoNewtonianShearStress : 0.0,
                BobNewtonianShearStress = stressReference == MeasurementTypesShearStress.BobNewtonianShearStress ? m.BobNewtonianShearStress : 0.0
            }).ToList(), stressReference).RheometerMeasurements;
        }

        [TestCase(MeasurementTypesShearStress.Torque)]
        [TestCase(MeasurementTypesShearStress.IsoNewtonianShearStress)]
        [TestCase(MeasurementTypesShearStress.BobNewtonianShearStress)]
        public void ReadingsAreCorrectedBeforeTheFit(MeasurementTypesShearStress stressReference)
        {
            CouetteRheometer rheometer = FannR1B1();
            GenericRheologicalModel fit = RheologicalModelCalibration.Calibrate(MudReadings(rheometer, stressReference), rheometer, RheologicalModelsEnum.HerschelBulkley, 323.15, 1e5);
            Assert.That(fit.CorrectedFlowCurve, Has.Count.EqualTo(MudSpeeds.Length));
            for (int i = 0; i < MudSpeeds.Length; i++)
            {
                Assert.That(fit.CorrectedFlowCurve![i].ShearRate, Is.EqualTo(MudShearRates[i]).Within(1.0).Percent);
                Assert.That(fit.CorrectedFlowCurve[i].ShearStress, Is.EqualTo(MudShearStresses[i]).Within(0.2).Percent);
            }
            Assert.That(fit.HerschelBulkleyYieldStress, Is.EqualTo(5.0).Within(1.0).Percent);
            Assert.That(fit.HerschelBulkleyViscosityInfty, Is.EqualTo(0.3).Within(3.0).Percent);
            Assert.That(fit.HerschelBulkleyConsistencyIndex, Is.EqualTo(0.65).Within(1.0).Percent);
        }

        [TestCase(RheologicalModelsEnum.PowerLaw)]
        [TestCase(RheologicalModelsEnum.Bingham)]
        [TestCase(RheologicalModelsEnum.RobertsonStiff)]
        [TestCase(RheologicalModelsEnum.Quemada)]
        public void AllModelsAreFittedToTheCorrectedReadings(RheologicalModelsEnum model)
        {
            CouetteRheometer rheometer = FannR1B1();
            GenericRheologicalModel fit = RheologicalModelCalibration.Calibrate(MudReadings(rheometer), rheometer, model, 323.15, 1e5);
            Assert.That(fit.CorrectedFlowCurve, Has.Count.EqualTo(MudSpeeds.Length));
            List<RheometerMeasurement> corrected = fit.CorrectedFlowCurve!.Select(p => new RheometerMeasurement { IsoNewtonianShearRate = p.ShearRate, IsoNewtonianShearStress = p.ShearStress }).ToList();
            Assert.That(MainParameter(fit), Is.EqualTo(MainParameter(RheologicalModelCalibration.Calibrate(corrected, null, model, 323.15, 1e5))).Within(1e-9).Percent);
        }

        [Test]
        public void ReadingsThatCannotBeCorrectedAreFittedAsTheyAre()
        {
            CouetteRheometer rheometer = FannR1B1();
            List<RheometerMeasurement> readings = MudReadings(rheometer);
            GenericRheologicalModel uncorrected = RheologicalModelCalibration.Calibrate(readings, null, RheologicalModelsEnum.PowerLaw, 323.15, 1e5);
            Assert.That(uncorrected.CorrectedFlowCurve, Is.Null);
            foreach (CouetteRheometer incomplete in new[] { new CouetteRheometer(), new CouetteRheometer { BobRadius = 0.017245, Gap = 0.00117, BobLength = 0.0381 } })
            {
                GenericRheologicalModel fit = RheologicalModelCalibration.Calibrate(readings, incomplete, RheologicalModelsEnum.PowerLaw, 323.15, 1e5);
                Assert.That(fit.CorrectedFlowCurve, Is.Null);
                Assert.That(fit.PowerLawViscosityInfty, Is.EqualTo(uncorrected.PowerLawViscosityInfty));
            }
            GenericRheologicalModel twoSpeeds = RheologicalModelCalibration.Calibrate(readings.Take(2), rheometer, RheologicalModelsEnum.PowerLaw, 323.15, 1e5);
            Assert.That(twoSpeeds.CorrectedFlowCurve, Is.Null);
            Assert.That(twoSpeeds.PowerLawViscosityInfty, Is.Not.Null);
        }
    }
}
