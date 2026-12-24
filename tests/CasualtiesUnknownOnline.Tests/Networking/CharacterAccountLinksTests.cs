using System;
using System.IO;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Networking;

public sealed class CharacterAccountLinksTests
{
	private static CharacterAccountLinks Open(string path)
	{
		var links = new CharacterAccountLinks(NullLogger.Instance);
		links.Load(path);
		return links;
	}

	[Fact]
	public void OnlyTheMostRecentlyVerifiedComputerCanRepresentTheAccount()
	{
		var path = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		var links = Open(path);
		var a = IpDirectIdentity.Open(null);
		var b = IpDirectIdentity.Open(null);
		var keyA = PlayerKey.ForDirect(a.Fingerprint);
		var keyB = PlayerKey.ForDirect(b.Fingerprint);
		var account = PlayerKey.ForSteam(7);
		Assert.Equal([keyA], links.ForDirect(a.Fingerprint));
		Assert.Equal([account], links.ForSteam(7));
		Assert.True(links.Verify(CharacterAccountLinks.Proof(a, 9, 8, 7), 9, 8, 7));
		Assert.Equal([account, keyA], Open(path).ForDirect(a.Fingerprint));
		Assert.True(links.Verify(CharacterAccountLinks.Proof(b, 9, 8, 7), 9, 8, 7));
		var persisted = Open(path);
		Assert.Equal([account, keyA, keyB], persisted.ForSteam(7));
		Assert.Equal([account, keyA, keyB], persisted.ForDirect(b.Fingerprint));
		Assert.Equal([keyA], persisted.ForDirect(a.Fingerprint));
		Assert.False(persisted.Verify(CharacterAccountLinks.Proof(a, 9, 8, 6), 9, 8, 6));
		Assert.Equal([PlayerKey.ForSteam(6)], persisted.ForSteam(6));
		Assert.Equal([account, keyA, keyB], Open(path).ForDirect(b.Fingerprint));
	}

	[Fact]
	public void ReopenedLinksLetOnlyTheCurrentComputerClaimTheSteamCharacterAfterContinue()
	{
		var path = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		var links = Open(path);
		var first = IpDirectIdentity.Open(null);
		var latest = IpDirectIdentity.Open(null);
		var unrelated = IpDirectIdentity.Open(null);
		Assert.True(links.Verify(CharacterAccountLinks.Proof(first, 9, 8, 7), 9, 8, 7));
		Assert.True(links.Verify(CharacterAccountLinks.Proof(latest, 9, 8, 7), 9, 8, 7));
		var persisted = Open(path);
		var archived = new SavedCharacter(PlayerKey.ForSteam(7), new CharacterDataMsg(), "Twin");
		PlayerIdentity[] others =
		[
			new(6, "Twin", persisted.ForSteam(6)),
			new(21, "Twin", persisted.ForDirect(first.Fingerprint)),
			new(22, "Twin", persisted.ForDirect(unrelated.Fingerprint)),
		];
		var early = WorldCharacterBinder.Resolve([archived], others);
		Assert.Empty(early.Claimed);
		Assert.Same(archived, Assert.Single(early.Unclaimed));

		var late = WorldCharacterBinder.Resolve(early.Unclaimed,
			[.. others, new(23, "Renamed", persisted.ForDirect(latest.Fingerprint))]);
		Assert.Empty(late.Refusals);
		Assert.Empty(late.Unclaimed);
		Assert.Equal((archived, 23UL), Assert.Single(late.Claimed));

		var direct = archived with { PlayerKey = PlayerKey.ForDirect(first.Fingerprint) };
		var steam = WorldCharacterBinder.Resolve([direct],
			[new(6, "Twin", persisted.ForSteam(6)), new(7, "Renamed", persisted.ForSteam(7))]);
		Assert.Equal((direct, 7UL), Assert.Single(steam.Claimed));
	}

	[Fact]
	public void TheStatementBindsToTheAdmittedSteamSenderHostAndLobby()
	{
		var path = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		var links = Open(path);
		var a = IpDirectIdentity.Open(null);
		var proof = CharacterAccountLinks.Proof(a, 9, 8, 7);
		Assert.False(links.Verify(null, 9, 8, 7));
		Assert.False(links.Verify([], 9, 8, 7));
		Assert.False(links.Verify(proof, 9, 8, 6));
		Assert.False(links.Verify(proof, 9, 6, 7));
		Assert.False(links.Verify(proof, 6, 8, 7));
		proof[^1] ^= 1;
		Assert.False(links.Verify(proof, 9, 8, 7));
		Assert.False(File.Exists(path));
		Assert.Equal([PlayerKey.ForSteam(7)], links.ForSteam(7));
	}

	[Theory]
	[InlineData("{")]
	[InlineData("[{}]")]
	[InlineData("[{\"Key\":\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\",\"Value\":7}]")]
	public void BadAccountDataIsNeverSilentlyReplaced(string content)
	{
		var path = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		File.WriteAllText(path, content);
		var links = Open(path);
		var a = IpDirectIdentity.Open(null);
		Assert.False(links.Verify(CharacterAccountLinks.Proof(a, 9, 8, 7), 9, 8, 7));
		Assert.Equal([PlayerKey.ForDirect(a.Fingerprint)], links.ForDirect(a.Fingerprint));
		Assert.Equal(content, File.ReadAllText(path));
	}
}
