#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Ticketing.Configurations;

internal class ShowMovieConfiguration : IEntityTypeConfiguration<ShowMovie>
{
    public void Configure(EntityTypeBuilder<ShowMovie> builder)
    {
        builder.ToTable("ShowMovies", "Ticketing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Title).HasMaxLength(ShowMovie.TitleMaxLength).IsRequired();
    }
}
