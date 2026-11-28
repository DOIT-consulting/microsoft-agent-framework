using AgentFrameworkSamples.Workflows.Models;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.AI;
using System.Data;
using System.Text;

namespace AgentFrameworkSamples.Workflows.Executors;

internal partial class FlightAndHotelFinder : Executor
{
    private readonly AIAgent agent;
    private readonly IConfiguration configuration;

    internal FlightAndHotelFinder(IChatClient chatClient, IConfiguration configuration, int index)
        : base($"{nameof(FlightAndHotelFinder)}{index}")
    {
        this.configuration = configuration;

        AITool showTables = AIFunctionFactory.Create(ShowTablesAsync, name: "ShowTables");
        AITool sqlQuery = AIFunctionFactory.Create(SqlQueryAsync, name: "SqlQuery");

        agent = chatClient.AsAIAgent(
            new ChatClientAgentOptions
            {
                ChatOptions = new ChatOptions
                {
                    Instructions = $"""
                    You will need to match a flight and a hotel room on a specific date.
                    You can use the `ShowTables` tool to discover which tables exist in the database.
                    You can also use the `SqlQuery` tool to send sql query and get pertinent results.
                    For your queries, use the names of the locations provided.
                    For hotel rooms, consider the date of arrival of the flight. Assume a room will be free
                    for all all days the user needs to stay.
                    Dates should be formatted as YYYY-MM-DD when you create your SQL queries.
                    Today is {DateTime.Today:yyyy-MM-dd}. When the user gives dates without indicating
                    the year, assume the current year.
                    In case the user provides a date range, attempt to do a SQL query which will return
                    all rows in that range, but always limit the result to maximum 100 rows to prevent
                    abuse. Report what you found and if there was a match or not.
                    """,
                    Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None },
                    Tools = [showTables, sqlQuery]
                },
            });
        this.configuration = configuration;
    }

    [MessageHandler]
    internal async ValueTask<TripSuggestion?> HandleAsync(
    OrderedDestinationSuggestion input,
    IWorkflowContext ctx,
    CancellationToken cancellationToken = default)
    {
        AgentResponse<TripSuggestion?> response = await agent.RunAsync<TripSuggestion?>($"Find a flight and hotel for destination: {input.DestinationSuggestion.Destination}, departing from {input.DestinationSuggestion.Departure}. These are indications about the period: {input.DestinationSuggestion.DateIndications}");
        return response.Result;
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
        using SqliteConnection conn = new($"Data Source={travelDatabase}");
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
}
