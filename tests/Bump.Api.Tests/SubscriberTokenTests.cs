using Bump.Api.Mail.MailTemplates;
using Bump.Api.Services;

namespace Bump.Api.Tests;

// Outage, recovery and announcement emails rebuild the unsubscribe link from the
// stored token, so the token in the link must decode back to exactly what is
// stored. When the stored value was a hash, every such link failed.
public class SubscriberTokenTests
{
    [Fact]
    public void A_link_built_from_the_stored_token_decodes_back_to_it()
    {
        var (token, raw) = SubscriberRepository.NewUnsubscribeToken();

        Assert.Equal(token, SubscriberRepository.EncodeToken(raw));
        Assert.Equal(raw, SubscriberRepository.DecodeToken(token));
    }

    [Fact]
    public void Tokens_are_url_safe()
    {
        for (var i = 0; i < 50; i++)
        {
            var (token, _) = SubscriberRepository.NewUnsubscribeToken();
            Assert.DoesNotContain('+', token);
            Assert.DoesNotContain('/', token);
            Assert.DoesNotContain('=', token);
        }
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("a")]
    public void A_mangled_token_decodes_to_nothing(string token)
    {
        Assert.Null(SubscriberRepository.DecodeToken(token));
    }

    [Fact]
    public void Added_notice_names_the_board_and_offers_a_way_out()
    {
        var mail = SubscriberAdded.Build("a@example.com", "Acme", "https://status.acme.example", "https://bump.example/unsubscribe?token=t");
        Assert.Equal("You are subscribed to Acme status updates", mail.Subject);
        Assert.Contains("An operator added this address.", mail.Text);
        Assert.Contains("https://status.acme.example", mail.Text);
        Assert.Contains("unsubscribe?token=t", mail.Text);
    }
}
