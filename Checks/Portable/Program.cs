if (await RecipeOperationChecks.TryRunChildAsync(args)) return 0;

string scratch = Path.Combine(Path.GetTempPath(), "KillerBench-portable-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
try
{
    BenchListChecks.Run();
    await RecipeRecordFormatChecks.RunAsync(scratch);
    await RecipeEngineChecks.RunAsync(scratch);
    await RecipeOperationChecks.RunAsync();
    await RecipeOperationChecks.RunFileAsync(scratch);
    await LinuxEngineChecks.RunAsync(scratch);
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine("FAIL: " + error);
    return 1;
}
finally { Directory.Delete(scratch, true); }
