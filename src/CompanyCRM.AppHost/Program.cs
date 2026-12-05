// Prevent Visual Studio from injecting unresolvable hosting startup assemblies into child processes
Environment.SetEnvironmentVariable("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES", "");
Environment.SetEnvironmentVariable("ASPNETCORE_PREVENTHOSTINGSTARTUP", "true");

var builder = DistributedApplication.CreateBuilder(args);

var keycloak = builder.AddContainer("keycloak", "quay.io/keycloak/keycloak", "26.0")
    .WithHttpEndpoint(port: 8080, targetPort: 8080, name: "http")
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
    .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin")
    .WithBindMount("./Realms", "/opt/keycloak/data/import")
    .WithArgs("start-dev", "--import-realm");

var api = builder.AddDotnetProject("api", "../CompanyCRM.Api/CompanyCRM.Api.csproj")
    .WithExternalHttpEndpoints()
    .WithEnvironment("Keycloak__Authority", "http://localhost:8080")
    .WithEnvironment("Keycloak__Realm", "companycrm")
    .WithEnvironment("Keycloak__ClientId", "companycrm-web")
    .WithEnvironment("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES", "")
    .WithEnvironment("ASPNETCORE_PREVENTHOSTINGSTARTUP", "true");

builder.AddViteApp("web", "../companycrm-web")
    .WithReference(api)
    .WithHttpEndpoint(env: "PORT")
    .WithExternalHttpEndpoints()
    .WithEnvironment("ASPNETCORE_HOSTINGSTARTUPASSEMBLIES", "")
    .WithEnvironment("ASPNETCORE_PREVENTHOSTINGSTARTUP", "true");

builder.Build().Run();
