using Bindito.Core;
using Timberborn.Debugging;
using Timberborn.NaturalResourcesModelSystem;
using Timberborn.NeedSystem;
using Timberborn.TemplateInstantiation;
using Timberborn.WaterSourceSystem;

namespace FourSeasons {
  [Context("Game")]
  public class FourSeasonsConfigurator : Configurator {
    protected override void Configure() {
      Bind<SeasonService>().AsSingleton();
      Bind<SeasonalAppetites>().AsSingleton();
      Bind<FoliageColorer>().AsSingleton();
      Bind<GroundSnow>().AsSingleton();
      Bind<SeasonPanel>().AsSingleton();
      Bind<SeasonalRiverFlow>().AsTransient();
      Bind<SeasonalAppetite>().AsTransient();
      Bind<SeasonalFoliage>().AsTransient();
      MultiBind<IDevModule>().To<SeasonDevModule>().AsSingleton();
      MultiBind<TemplateModule>().ToProvider(ProvideTemplateModule).AsSingleton();
    }

    private static TemplateModule ProvideTemplateModule() {
      var builder = new TemplateModule.Builder();
      builder.AddDecorator<WaterSource, SeasonalRiverFlow>();
      builder.AddDecorator<NeedManager, SeasonalAppetite>();
      builder.AddDecorator<NaturalResourceModel, SeasonalFoliage>();
      return builder.Build();
    }
  }
}
