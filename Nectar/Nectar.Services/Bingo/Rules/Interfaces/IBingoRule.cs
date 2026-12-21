using System.Text.Json.Serialization;

namespace Nectar.Services.Bingo.Rules;


[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TagRule), "tag")]
[JsonDerivedType(typeof(ReleaseYearRule), "releaseYear")]
[JsonDerivedType(typeof(TitleStartsWithRule), "titleStartsWith")]
[JsonDerivedType(typeof(NewDeveloperOrPublisherRule), "newDeveloperOrPublisher")]
[JsonDerivedType(typeof(StartedButUnfinishedRule), "startedButUnfinished")]
[JsonDerivedType(typeof(AlwaysRule), "always")]
[JsonDerivedType(typeof(RandomGameRule), "randomGame")]
[JsonDerivedType(typeof(AnyOfRule), "anyOf")]
[JsonDerivedType(typeof(AllOfRule), "allOf")]
public interface IBingoRule
{
    Task<bool> IsCompletedAsync(BingoRuleContext context, CancellationToken cancellationToken = default);
}
