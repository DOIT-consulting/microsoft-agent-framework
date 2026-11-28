var builder = DistributedApplication.CreateBuilder(args);

builder.AddJavaScriptApp("Client", "../Client");
builder.AddProject<Projects.Example08_ReactAgUi>("Backend");

builder.Build().Run();
