# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

MasterNet is an ASP.NET Core Web API (.NET 10, SDK pinned in `global.json`) for managing courses, instructors, prices, ratings and photos, built in a Clean Architecture layout. The `*.zip` files at the root and in `resources/` are course-episode snapshots (S02E01, S10E02, …), not part of the build.

## Commands

```bash
dotnet build MasterNet.sln
dotnet run --project src/MasterNet.WebApi          # http://localhost:5001, Scalar UI at /scalar/v1 (Development only)
dotnet test tests/MasterNet.Application.UnitTests
dotnet test tests/MasterNet.Application.UnitTests --filter "FullyQualifiedName~SomeTestName"   # single test

# Database (SQL Server in Docker, port 1433; password must match appsettings.json)
docker compose up -d

# EF Core migrations (DbContext lives in Persistence, startup is WebApi)
dotnet ef migrations add <Name> --project src/MasterNet.Persistence --startup-project src/MasterNet.WebApi --output-dir Migrations
dotnet ef database update --project src/MasterNet.Persistence --startup-project src/MasterNet.WebApi
```

On startup the app runs `Database.MigrateAsync()` (`WebApi/Extensions/DataSeed.cs`), and EF's `UseAsyncSeeding` (in `Persistence/DependencyInjection.cs`) seeds roles/users/claims plus data from `Persistence/SeedData/*.json`. So a running SQL Server is required to start the API. A SQLite provider is wired but commented out in the same file.

The test project currently has xUnit + Moq references but no test files.

## Architecture

Project references: `Domain` ← `Persistence` ← `Application` ← `Infrastructure` ← `WebApi`. Note that **Application references Persistence directly**: query handlers inject `MasterNetDbContext` and use EF/`Include` directly, while command handlers go through `IUnitOfWork` / `IGenericRepository<T>` (defined in `Domain/Abstractions`).

### Home-grown libraries (`libs/`) — not the NuGet packages

- **Core.MediatOR** — a MediatR look-alike. Inject `IMediatOR` (not `IMediator`) and call `Send`. `AddMediatOR(assembly)` reflection-scans for `IRequestHandler<,>` implementations, including `internal` and nested classes. `IPipelineBehavior<,>` instances are resolved from DI and wrapped around the handler.
- **Core.Mappy** — an AutoMapper look-alike with `IMapper`, `CreateMap<,>`, and a `ProjectTo<T>(mapper.ConfigurationProvider)` `IQueryable` extension. Profiles implement `IMappingProfile` (see `Application/Configs/ConfigMapping.cs`). `RegisterMappings(assembly)` exists but isn't called at startup, so check how a mapping resolves before relying on a profile.

### Application feature pattern (vertical slices)

Each use case is a folder like `Application/Courses/CourseCreate/` with one outer static-style class (for example `CreateCourseCommand`) that nests:
- a `record ...Request : IRequest<Result<T>>` (commands also implement `ICommandBase`),
- an `internal class ...Handler : IRequestHandler<...>`,
- optionally a `...Validator : IValidator<Request>` (custom `Application/Core/IValidator`, not FluentValidation).

Controllers import these with `using static ...CreateCourseCommand;`. Validators are auto-registered by reflection in `Application/DependencyInjection.cs` and run by `ValidationBehavior`. If the response type is `Result<T>`, validation failures become `Result<T>.Failure(errors)`; otherwise the behavior throws `ValidationException`.

### Web layer

- Controllers return `this.FromResult(result)` (`WebApi/Extensions/ResultExtensions.cs`), which maps `Result<T>` to 200 / 400 `ValidationProblemDetails` / 400 `ProblemDetails`.
- `ExceptionMiddleware` handles unhandled/`AppException` errors.
- Auth: JWT bearer (`TokenKey` in config; tokens issued by `Infrastructure/Security/TokenService`) plus ASP.NET Identity (`AppUser` in Persistence). Authorization uses claim-based policies: constants in `Domain/Security/PolicyMaster.cs`, registered in `WebApi/Extensions/PoliciesConfiguration.cs`, and granted to roles as `CustomClaims.POLICIES` claims during seeding. Adding a new policy means updating all three.
- OData is exposed at `/odata/courses` (EDM built in `Program.cs`).
- External services: Cloudinary (`IPhotoService`, `CloudinarySettings`) and CSV reports via CsvHelper (`IReportService<T>`). These are registered in `Program.cs`, while `Infrastructure.AddInfrastructure()` is currently empty.

Comments and some messages in the code are in Spanish.
