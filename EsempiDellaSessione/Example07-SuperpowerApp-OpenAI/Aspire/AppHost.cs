var builder = DistributedApplication.CreateBuilder(args);

builder.AddJavaScriptApp("Client", "../Client")
    .WithHttpEndpoint(port: 5173, targetPort: 5173, isProxied: false)
    .WithExternalHttpEndpoints();

builder.AddProject<Projects.Example07_SuperpowerApp_OpenAI>("Backend");

builder.Build().Run();
