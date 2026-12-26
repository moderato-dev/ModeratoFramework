using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;

namespace ModeratoModule.Infrastructure.Database;

public static class ModeratoModuleMessagingBuilderExtensions
{
    public static ModuleMessagingBuilder UseModeratoModuleDatabase(this ModuleMessagingBuilder messaging) =>
        messaging
            .UseEntityFrameworkOutbox<ModeratoModuleDbContext>()
            .UseEntityFrameworkAuditing<ModeratoModuleDbContext>(_ => { });
}
