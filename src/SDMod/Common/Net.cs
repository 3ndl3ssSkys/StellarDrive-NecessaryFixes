using FishNet;
using FishNet.Managing;

namespace SDMod.Common;

public static class Net
{
	public static NetworkManager Manager
	{
		get
		{
			try
			{
				return InstanceFinder.NetworkManager;
			}
			catch
			{
				return null;
			}
		}
	}

	public static bool IsServer
	{
		get
		{
			NetworkManager manager = Manager;
			if (manager != null && manager.ServerManager != null)
			{
				return manager.ServerManager.Started;
			}
			return false;
		}
	}

	public static bool IsClient
	{
		get
		{
			NetworkManager manager = Manager;
			if (manager != null && manager.ClientManager != null)
			{
				return manager.ClientManager.Started;
			}
			return false;
		}
	}

	public static bool IsGuest
	{
		get
		{
			if (IsClient)
			{
				return !IsServer;
			}
			return false;
		}
	}
}
