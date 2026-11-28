using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.AI;
using System.Data;
using System.Text;
using Workflows.Models.AgentCommands;

namespace MafDemo.Workflows.Executors;

internal partial class FlightAndHotelFinder : Executor
{
    private readonly AIAgent agent;
    private readonly IConfiguration configuration;

    internal FlightAndHotelFinder(IChatClient chatClient, IConfiguration configuration, int index)
        : base($"{nameof(FlightAndHotelFinder)}{index}")
    {
        this.configuration = configuration;

        AITool sqlQuery = AIFunctionFactory.Create(SqlQueryAsync, name: "SqlQuery");
        AITool totalPriceCalculator = AIFunctionFactory.Create(CalculateTotalPrice, name: "CalculateTotalPrice");
        AIContextProvider databaseSchemaProvider = new DatabaseSchemaContextProvider(ShowTablesAsync);

        agent = chatClient.AsAIAgent(
            new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions
                {
                    Instructions = $"""
                    You will need to match a flight and a hotel room on a specific date.
                    You must use the `SqlQuery` tool to send sql query and get pertinent results.
                    For your queries, use the names of the locations provided.
                    For hotel rooms, consider the date of arrival of the flight. Assume a room will be free
                    for all all days the user needs to stay.
                    Dates should be formatted as YYYY-MM-DD when you create your SQL queries.
                    Today is {DateTime.Today:yyyy-MM-dd}. When the user gives dates without indicating
                    the year, assume the current year.
                    In case the user provides a date range, attempt to do a SQL query which will return
                    all rows in that range, but always limit the result to maximum 100 rows to prevent
                    abuse. Report what you found and if there was a match or not.
                    When calculating the total price, multiply the room price by the number of nights
                    the user wants to stays, then add that number to the flight price. Assume the user
                    only wants the flight to the destination.
                    Use the `CalculateTotalPrice` tool to compute the order total. Just pass the
                    room and flight prices, the currencies, and the number of nights.
                    The calculation is subject to discounts and commissions.
                    """,
                    Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None },
                    Tools = [sqlQuery, totalPriceCalculator]
                },
                AIContextProviders = [databaseSchemaProvider]
            });
    }

    [MessageHandler]
    internal async ValueTask<FindFlightAndHotelResult> HandleAsync(
        FindFlightAndHotelCommand input,
        IWorkflowContext ctx,
        CancellationToken cancellationToken = default)
    {
        if (input.DestinationSuggestion is null)
        {
            return FindFlightAndHotelResult.Empty();
        }

        try
        {
            AgentResponse<FindFlightAndHotelResult?> response = await agent.RunAsync<FindFlightAndHotelResult?>($"Find a flight and hotel for destination: {input.DestinationSuggestion.Destination}, departing from {input.DestinationSuggestion.Departure}. These are indications about the period: {input.DestinationSuggestion.DateIndications}");
            return response.Result ?? FindFlightAndHotelResult.Empty(input.DestinationSuggestion.Destination);
        }
        catch
        {
            // TODO: Log exception
            return FindFlightAndHotelResult.Empty(input.DestinationSuggestion.Destination);
        }
    }

    Money CalculateTotalPrice(string currency, decimal flightPricePerPerson, decimal roomPricePerNight, decimal nights)
    {
        decimal commission = 25.0m;
        return new Money(currency, flightPricePerPerson + roomPricePerNight * nights + commission);
    }

    async Task<string> ShowTablesAsync()
    {
        string[] tables = ["Rooms", "Flights"];
        StringBuilder sb = new();
        foreach (string table in tables)
        {
            string sql = await SqlQueryAsync($"""
            SELECT sql
            FROM sqlite_schema
            WHERE type = 'table' AND name = '{table}';
            """);
            sb.AppendLine(sql);
        }

        return sb.ToString();
    }

    async Task<string> SqlQueryAsync(string query)
    {
        string? travelDatabase = configuration.GetConnectionString("TravelDatabase");
        string resolvedDb = File.Exists(travelDatabase) ? travelDatabase : (File.Exists(Path.Combine(AppContext.BaseDirectory, travelDatabase ?? "")) ? Path.Combine(AppContext.BaseDirectory, travelDatabase ?? "") : (travelDatabase ?? "travel.db"));
        using SqliteConnection conn = new($"Data Source={resolvedDb}");
        await conn.OpenAsync();

        using SqliteCommand cmd = conn.CreateCommand();

        // TODO: evaluate the query
        cmd.CommandText = query;

        try
        {
            using SqliteDataReader reader = await cmd.ExecuteReaderAsync();

            using DataTable table = new();
            table.Load(reader);
            string columns = string.Join("; ", table.Columns.OfType<DataColumn>().Select(c => c.ColumnName));
            string rows = string.Join(Environment.NewLine,
                table.Rows.OfType<DataRow>().Select(x => string.Join("; ", x.ItemArray)));

            return $"{columns}\n{rows}";
        }
        catch (Exception exc)
        {
            return $"Error: {exc.ToString()}";
        }
    }

    class DatabaseSchemaContextProvider(Func<Task<string>> databaseSchemaProvider) : AIContextProvider
    {
        protected override async ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken ct = default)
        {
            string databaseSchema = await databaseSchemaProvider();
            return new AIContext
            {
                Instructions = $"Schema of the database tables: {databaseSchema}"
            };
        }
    }
}
