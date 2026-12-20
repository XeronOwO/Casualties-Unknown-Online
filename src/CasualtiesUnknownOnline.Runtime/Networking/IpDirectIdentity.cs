using System;
using System.IO;
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace CasualtiesUnknownOnline.Runtime.Networking;

/// <summary>A local signing key, separate from exportable settings and world archives.</summary>
internal sealed class IpDirectIdentity
{
	private readonly Ed25519PrivateKeyParameters _key;

	private IpDirectIdentity(byte[] seed)
	{
		_key = new Ed25519PrivateKeyParameters(seed, 0);
		PublicKey = _key.GeneratePublicKey().GetEncoded();
		Fingerprint = Identify(PublicKey, out var id);
		PeerId = id;
	}

	internal byte[] PublicKey { get; }
	internal string Fingerprint { get; }
	internal ulong PeerId { get; }

	internal static string Identify(byte[] publicKey, out ulong peerId)
	{
		using var hash = SHA256.Create();
		var digest = hash.ComputeHash(publicKey);
		peerId = IpDirectFrames.ReadUInt64(digest, 0);
		if (peerId <= IpDirectTransport.HostPeerId)
		{
			throw new InvalidDataException("Reserved IP-direct routing id.");
		}

		return BitConverter.ToString(digest).Replace("-", "").ToLowerInvariant();
	}

	internal static IpDirectIdentity Open(string? file)
	{
		var seed = new byte[32];
		try
		{
			if (file is not null && File.Exists(file))
			{
				using var input = new BinaryReader(File.OpenRead(file));
				if (input.BaseStream.Length != 64)
				{
					throw new InvalidDataException("Invalid IP-direct key file. Restore the original file from backup.");
				}

				seed = input.ReadBytes(32);
				var existing = new IpDirectIdentity(seed);
				if (!existing.PublicKey.AsSpan().SequenceEqual(input.ReadBytes(32)))
				{
					throw new InvalidDataException("IP-direct key mismatch. Restore the original file from backup.");
				}

				return existing;
			}

			RandomNumberGenerator.Fill(seed);
			var identity = new IpDirectIdentity(seed);
			if (file is not null)
			{
				// Creation must never overwrite a key created by a concurrent launch.
				using var output = new BinaryWriter(File.Open(file, FileMode.CreateNew, FileAccess.Write, FileShare.None));
				output.Write(seed);
				output.Write(identity.PublicKey);
			}

			return identity;
		}
		finally
		{
			Array.Clear(seed, 0, seed.Length);
		}
	}

	internal byte[] Sign(byte[] message)
	{
		var signer = new Ed25519Signer();
		signer.Init(true, _key);
		signer.BlockUpdate(message, 0, message.Length);
		return signer.GenerateSignature();
	}

	internal static bool Verify(byte[] publicKey, byte[] message, byte[] signature)
	{
		var verifier = new Ed25519Signer();
		verifier.Init(false, new Ed25519PublicKeyParameters(publicKey, 0));
		verifier.BlockUpdate(message, 0, message.Length);
		return verifier.VerifySignature(signature);
	}
}
