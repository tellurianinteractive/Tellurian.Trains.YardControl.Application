namespace YardController.Web.Services;

internal static class StationDesignExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>The design mode: one store for the station files, and a draft for each browser page.</summary>
        public IServiceCollection AddStationDesign() => services
            .AddSingleton<IStationFileStore, StationFileStore>()
            .AddScoped<StationDesignSession>();
    }
}
