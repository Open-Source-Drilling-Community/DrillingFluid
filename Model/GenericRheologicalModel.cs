using System.Collections.Generic;
using NORCE.Drilling.DrillingFluid.ModelShared;

namespace NORCE.Drilling.DrillingFluid.Model
{
    public class GenericRheologicalModel
    {
        /// <summary>
        /// Enum with available models for calibration
        /// </summary>
        public RheologicalModelsEnum RheologicalModelUsed { get; set; }
        /// <summary>
        /// Temperature of the measurements
        /// </summary>
        public double Temperature { get; set; }
        /// <summary>
        /// Pressure of the measurements
        /// </summary>
        public double Pressure { get; set; }
        /// <summary>
        /// The readings that the model is fitted to: shear rates [1/s] and shear stresses [Pa] at the bob, corrected for the non-Newtonian flow in the
        /// gap (Skadsem and Saasen 2019) and at the ends of the bob (Lac and Parry 2017). Null when the readings could not be corrected, and for
        /// fits from before the correction was added. The model is then fitted to the ISO Newtonian values.
        /// </summary>
        public List<ShearRateAndStress>? CorrectedFlowCurve { get; set; }
        
        /// <summary>
        /// Power law model viscosity coefficient
        /// </summary>
        public double? PowerLawViscosityInfty { get; set; }
        /// <summary>
        /// Power law model expoent (consistency index)
        /// </summary>
        public double? PowerLawConsistencyIndex { get; set; }
        /// <summary>
        /// Bingham plastic viscosity
        /// </summary>
        public double? BinghamViscosityInfty { get; set; }
        /// <summary>
        /// Bingham plastic yield stress
        /// </summary>
        public double? BinghamYieldStress { get; set; }
        /// <summary>
        /// Herschel-Bulkley viscosity coefficient
        /// </summary>
        public double? HerschelBulkleyViscosityInfty { get; set; }
        /// <summary>
        /// Herschel-Bulkley yield stress
        /// </summary>
        public double? HerschelBulkleyYieldStress { get; set; }
        /// <summary>
        /// Herschel-Bulkley expoent (consistency index)
        /// </summary>
        public double? HerschelBulkleyConsistencyIndex { get; set; }
        /// <summary>
        /// Quemada viscosity coefficient
        /// </summary>
        public double? QuemadaViscosityInfty { get; set; }
        /// <summary>
        /// Quemada characteristic shear-rate
        /// </summary>
        public double? QuemadaCharacteristicShearRate { get; set; }
        /// <summary>
        /// Quemada expoent
        /// </summary>
        public double? QuemadaConsistencyIndex { get; set; }
        /// <summary>
        /// Quemada Xi value
        /// </summary>
        public double? QuemadaXi { get; set; }
        /// <summary>
        /// Robertson-Stiff yield stress
        /// </summary>
        public double? RobertsonStiffYieldStress { get; set; }
        /// <summary>
        /// Robertson-Stiff Characteristic Shear-Rate
        /// </summary>
        public double? RobertsonStiffCharacteristicShearRate { get; set; }
        /// <summary>
        /// Robertson-Stiff Expoent
        /// </summary>
        public double? RobertsonStiffConsistencyIndex { get; set; }


    }//class
}//namespace