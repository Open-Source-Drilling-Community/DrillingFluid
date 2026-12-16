# DrillingFluid

The DrillingFluid repository hosts a microservice and client webapp for DrillingFluid.

# Solution architecture

The solution is composed of:
- **ModelSharedIn**
  - contains C# auto-generated classes of Model dependencies
  - these dependencies are stored as json files (following the OpenApi standard) and C# classes are generated on execution of the program
  - *dependencies* = some external microservices (OpenApi schemas in json format)
- **Model**
  - defines the main classes and methods to run the microservice
  - fits the rheological models (power law, Bingham, Herschel-Bulkley, Quemada, Robertson-Stiff) to the flow curves with the NuGet package OSDC.DotnetLibraries.Drilling.Rheology. The readings are first corrected for the non-Newtonian flow in the gap (Skadsem and Saasen 2019) and at the ends of the bob (Lac and Parry 2017). The corrected points are returned in `CorrectedFlowCurve`, which is null when the readings cannot be corrected: incomplete rheometer dimensions, fewer than three speeds, or no Herschel-Bulkley law that fits them. The model is then fitted to the ISO Newtonian values. The parameters are null when a model cannot be fitted to the readings
  - *dependencies* = BaseModels, OSDC.DotnetLibraries.Drilling.Rheology
- **Service**
  - defines the proper microservice API
  - *dependencies* = Model
- **ModelSharedOut**
  - contains C# auto-generated classes for microservice clients dependencies
  - these dependencies are stored as json files (following the OpenAPI standard) and C# classes are generated on execution of the program
  - these dependencies include the OpenApi schema of the microservice itself as well as other dependencies that may be useful to run the microservice
  - *dependencies* = DrillingFluid.json + some external microservices (OpenApi schemas in json format)
- **ModelTest**
  - performs unit tests on the Model (in particular for base computations)
  - *dependencies* = Model
- **ServiceTest**
  - microservice client that performs unit tests on the microservice (by default, an instance of the microservice must be running on http port 8080 to run tests)
  - *dependencies* = ModelShared
- **WebApp**
  - microservice web app client that manages data associated with DrillingFluid and allow to interact with the microservice
  - *dependencies* = ModelShared
- **home** (auto-generated)
  - data are persisted in the microservice container using the Sqlite database located at *home/DrillingFluid.db*

# Security/Confidentiality

Data are persisted as clear text in a unique Sqlite database hosted in the docker container.
Neither authentication nor authorization have been implemented.
Would you like or need to protect your data, docker containers of the microservice and webapp are available on dockerhub, under the digiwells organization, at:

https://hub.docker.com/?namespace=digiwells

More info on how to run the container and map its database to a folder on your computer, at:

https://github.com/NORCE-DrillingAndWells/DrillingAndWells/wiki

# Deployment

Microservice is available at:

https://dev.digiwells.no/DrillingFluid/api/DrillingFluid

https://app.digiwells.no/DrillingFluid/api/DrillingFluid

Web app is available at:

https://dev.digiwells.no/DrillingFluid/webapp/DrillingFluid

https://app.digiwells.no/DrillingFluid/webapp/DrillingFluid

The OpenApi schema of the microservice is available and testable at:

https://dev.digiwells.no/DrillingFluid/swagger (development server) 

https://app.digiwells.no/DrillingFluid/swagger (production server)

The microservice and webapp are deployed as Docker containers using Kubernetes and Helm. More info at:

https://github.com/NORCE-DrillingAndWells/DrillingAndWells/wiki

# Funding

The current work has been funded by the [Research Council of Norway](https://www.forskningsradet.no/) and [Industry partners](https://www.digiwells.no/about/board/) in the framework of the cent for research-based innovation [SFI Digiwells (2020-2028)](https://www.digiwells.no/) focused on Digitalization, Drilling Engineering and GeoSteering. 

# Contributors

**Eric Cayeux**, *NORCE Energy Modelling and Automation*

**Gilles Pelfrene**, *NORCE Energy Modelling and Automation*

**Andrew Holsaeter**, *NORCE Energy Modelling and Automation*

**Lucas Volpi**, *NORCE Energy Modelling and Automation*

## Persisted calculation-case lifecycle

`DrillingFluidOrder` is a persisted, immediately evaluated calculation case. OpenAPI binds the case, its caller-supplied fluid input, its server-derived completion result, and the GET/POST/PUT/DELETE operations to `OSDC.DotnetLibraries.Drilling.SemanticCatalogue` 0.16.0. DELETE uses the reviewed calculation-case deletion role; POST and PUT complete the calculation before their responses, and no progress projection or result paging is exposed.
