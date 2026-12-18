using System;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Serializing;
using FishNet.Transporting;

namespace SDMod.Common;

public class ModChannel<T> where T : struct, IBroadcast
{
	public Action<NetworkConnection, T> OnServer;

	public Action<T> OnClient;

	private bool _hooked;

	private bool _asServer;

	private bool _asClient;

	private NetworkManager _manager;

	private static bool _registered;

	public bool Hooked => _hooked;

	public ModChannel(Action<Writer, T> write, Func<Reader, T> read)
	{
		if (!_registered)
		{
			_registered = true;
			GenericWriter<T>.SetWrite(write);
			GenericReader<T>.SetRead(read);
		}
	}

	public void Update()
	{
		NetworkManager manager = Net.Manager;
		bool flag = manager != null && manager.ServerManager != null && manager.ServerManager.Started;
		bool flag2 = manager != null && manager.ClientManager != null && manager.ClientManager.Started;
		if (!flag && !flag2)
		{
			Unhook();
		}
		else
		{
			if (_hooked && (object)manager == _manager && _asServer == flag && _asClient == flag2)
			{
				return;
			}
			Unhook();
			try
			{
				if (flag)
				{
					manager.ServerManager.RegisterBroadcast<T>(ServerHandler);
				}
				if (flag2)
				{
					manager.ClientManager.RegisterBroadcast<T>(ClientHandler);
				}
				_hooked = true;
				_asServer = flag;
				_asClient = flag2;
				_manager = manager;
				Log.Msg("network channel " + typeof(T).Name + " ready (" + (flag ? "host" : "client") + ")");
			}
			catch (Exception ex)
			{
				Log.Once("chan-" + typeof(T).Name, "could not hook " + typeof(T).Name + ": " + ex.Message);
			}
		}
	}

	public void Unhook()
	{
		if (!_hooked)
		{
			return;
		}
		try
		{
			if (_manager != null)
			{
				if (_asServer && _manager.ServerManager != null)
				{
					_manager.ServerManager.UnregisterBroadcast<T>(ServerHandler);
				}
				if (_asClient && _manager.ClientManager != null)
				{
					_manager.ClientManager.UnregisterBroadcast<T>(ClientHandler);
				}
			}
		}
		catch
		{
		}
		_hooked = false;
		_manager = null;
	}

	private void ServerHandler(NetworkConnection conn, T msg, Channel ch)
	{
		try
		{
			OnServer?.Invoke(conn, msg);
		}
		catch (Exception ex)
		{
			Log.Once("srv-" + typeof(T).Name, typeof(T).Name + " server handler: " + ex);
		}
	}

	private void ClientHandler(T msg, Channel ch)
	{
		try
		{
			OnClient?.Invoke(msg);
		}
		catch (Exception ex)
		{
			Log.Once("cli-" + typeof(T).Name, typeof(T).Name + " client handler: " + ex);
		}
	}

	public bool ToServer(T msg)
	{
		NetworkManager manager = Net.Manager;
		if (manager == null || manager.ClientManager == null || !manager.ClientManager.Started)
		{
			return false;
		}
		manager.ClientManager.Broadcast(msg);
		return true;
	}

	public void ToClient(NetworkConnection conn, T msg)
	{
		NetworkManager manager = Net.Manager;
		if (!(manager == null) && !(manager.ServerManager == null) && manager.ServerManager.Started && !(conn == null))
		{
			manager.ServerManager.Broadcast(conn, msg);
		}
	}

	public void ToAll(T msg)
	{
		NetworkManager manager = Net.Manager;
		if (!(manager == null) && !(manager.ServerManager == null) && manager.ServerManager.Started)
		{
			manager.ServerManager.Broadcast(msg, requireAuthenticated: false);
		}
	}
}
