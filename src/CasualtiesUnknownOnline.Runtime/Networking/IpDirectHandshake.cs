using System;
using System.IO;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace CasualtiesUnknownOnline.Runtime.Networking;

/// <summary>Bind both public keys, fresh challenges and the signer's role to each connection.</summary>
internal static class IpDirectHandshake
{
	private const int TimeoutMs = 5000;
	private static readonly byte[] Prefix = Encoding.ASCII.GetBytes("CUO-IP-1");

	internal static string Connect(NetworkStream stream, IpDirectIdentity identity)
	{
		var host = ReadHello(stream);
		var guest = Hello(identity);
		var proof = identity.Sign(Transcript(host, guest, false));
		stream.Write(guest, 0, guest.Length);
		stream.Write(proof, 0, proof.Length);
		return Verify(host, guest, true, Read(stream, 64), out _);
	}

	internal static string Accept(NetworkStream stream, IpDirectIdentity identity, out ulong id, out byte[] confirmation)
	{
		var host = Hello(identity);
		stream.Write(host, 0, host.Length);
		var guest = ReadHello(stream);
		var fingerprint = Verify(host, guest, false, Read(stream, 64), out id);
		if (fingerprint == identity.Fingerprint)
		{
			throw new InvalidDataException("Host and guest cannot share the same IP-direct key.");
		}

		confirmation = identity.Sign(Transcript(host, guest, true));
		return fingerprint;
	}

	internal static byte[] Hello(IpDirectIdentity identity)
	{
		var hello = new byte[Prefix.Length + 64];
		Prefix.CopyTo(hello, 0);
		identity.PublicKey.CopyTo(hello, Prefix.Length);
		RandomNumberGenerator.Fill(hello.AsSpan(Prefix.Length + 32));
		return hello;
	}

	private static byte[] Read(NetworkStream stream, int length) =>
		IpDirectFrames.ReadExactly(stream, length, TimeoutMs)
		?? throw new IOException("IP-direct identity verification did not complete. Check the build and identity on both peers.");

	private static byte[] ReadHello(NetworkStream stream)
	{
		var hello = Read(stream, Prefix.Length + 64);
		if (!hello.AsSpan(0, Prefix.Length).SequenceEqual(Prefix))
		{
			throw new InvalidDataException("Incompatible IP-direct handshake.");
		}

		return hello;
	}

	internal static byte[] Transcript(byte[] host, byte[] guest, bool byHost)
	{
		var message = new byte[host.Length + guest.Length + 1];
		host.CopyTo(message, 0);
		guest.CopyTo(message, host.Length);
		message[message.Length - 1] = byHost ? (byte)1 : (byte)2;
		return message;
	}

	internal static string Verify(byte[] host, byte[] guest, bool byHost, byte[] signature, out ulong id)
	{
		var publicKey = (byHost ? host : guest).AsSpan(Prefix.Length, 32).ToArray();
		if (!IpDirectIdentity.Verify(publicKey, Transcript(host, guest, byHost), signature))
		{
			throw new InvalidDataException("Invalid IP-direct identity proof.");
		}

		return IpDirectIdentity.Identify(publicKey, out id);
	}
}
