using System;
using System.Collections.Generic;
using Managers.Interface.Model;
using Managers.Interface.Services;
using Players.Interface.Model;
using Ships.Interface.Model.Parts;
using Ships.Parts.Common;

namespace SDMod.Common;

public abstract class ModPartInteraction : PartInteraction
{
	public PartContext Context => PartContext;

	public override bool IsActive => true;

	public override float DetectionDistance => 2f;

	public abstract override IReadOnlyCollection<PartInteractionConfig> Interactions { get; }

	public abstract override bool Interact(InteractionType type);

	protected bool PickUpThis()
	{
		try
		{
			IShipInteractionNetworkService shipInteractionNetworkService = Svc.Get<IShipInteractionNetworkService>();
			shipInteractionNetworkService?.PickUpPart(new PartInteractNetworkRequest
			{
				ShipId = PartContext.ShipId,
				PartId = PartContext.PartId
			});
			return shipInteractionNetworkService != null;
		}
		catch (Exception ex)
		{
			Log.Warn("pick up: " + ex.Message);
			return false;
		}
	}

	protected void StartVanillaInteraction()
	{
		try
		{
			Svc.Get<IShipInteractionNetworkService>()?.StartInteractWithPart(new PartInteractNetworkRequest
			{
				ShipId = PartContext.ShipId,
				PartId = PartContext.PartId
			});
		}
		catch (Exception ex)
		{
			Log.Warn("interact: " + ex.Message);
		}
	}
}
