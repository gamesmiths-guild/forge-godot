// Copyright © Gamesmiths Guild.

using System.Linq;
using Gamesmiths.Forge.Attributes;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Tags;
using Godot;
using Godot.Collections;
using NumericsQuaternion = System.Numerics.Quaternion;
using NumericsVector2 = System.Numerics.Vector2;
using NumericsVector3 = System.Numerics.Vector3;

namespace Gamesmiths.Forge.Godot.Nodes;

/// <summary>
/// Walks the <see cref="CharacterBody2D"/> its parent <see cref="ForgeEntity"/> lives on, from the entity's input, in
/// the movement stage of each physics step.
/// </summary>
/// <remarks>
/// <para>It's the entity's <see cref="IForgeEntity.Mover"/>, so it moves after the input stage and before effects and
/// graphs: an ability this step's input activated has already added its tags, and a graph's Move Body 2D moves the body
/// after it.</para>
/// <para>In the floating motion mode, for top-down games, the body walks toward the move vector times the speed. In the
/// grounded motion mode, for side views, it walks on X only and falls by the project's default gravity times
/// <see cref="GravityScale"/> while it isn't on the floor. While the entity has any of the
/// <see cref="BlockingTags"/>, it stops walking, still falls, and its facing stays put.</para>
/// </remarks>
[Tool]
[GlobalClass]
[Icon("uid://dlf11c6vfg1n7")]
public partial class ForgeCharacterMovement2D : Node, IEntityMover, ICorrectionReceiver, IKnockbackReceiver
{
	// The project's gravity rather than the body's, which the physics server only works out as it steps the body, so
	// a tick simulated again would fall by whatever gravity the latest step found.
	private readonly Vector2 _gravity =
		ProjectSettings.GetSetting("physics/2d/default_gravity_vector").AsVector2()
		* ProjectSettings.GetSetting("physics/2d/default_gravity").AsSingle();

	private ForgeEntity? _entity;
	private CharacterBody2D? _body;
	private EntityAttribute? _speed;
	private TagContainer? _blockingTags;
	private bool _grounded;
	private bool _reportedMissingSpeed;
	private Vector2 _easing;
	private Vector2 _visualRest;
	private float _easingSpeed;

	/// <summary>
	/// Gets or sets the attribute the speed is read from, as <c>Set.Attribute</c>. Its decimal places give its unit, so
	/// <c>30000</c> with two decimal places is 300 pixels per second.
	/// </summary>
	[Export]
	public string SpeedAttribute
	{
		get;
		set
		{
			field = value;
			_speed = null;
			_reportedMissingSpeed = false;
		}
	} = string.Empty;

	/// <summary>
	/// Gets or sets how fast the body speeds up toward the move vector, in pixels per second squared.
	/// </summary>
	[Export]
	public float Acceleration { get; set; } = 4500f;

	/// <summary>
	/// Gets or sets how fast the body slows down with no move input, in pixels per second squared.
	/// </summary>
	[Export]
	public float Friction { get; set; } = 6000f;

	/// <summary>
	/// Gets or sets the tags that stop the body walking and turning while the entity has any of them.
	/// </summary>
	[Export]
	public ForgeTagContainer BlockingTags
	{
		get;
		set
		{
			field = value;
			_blockingTags = null;
		}
	} = new();

	/// <summary>
	/// Gets or sets a value indicating whether the body turns to face the input's aim.
	/// </summary>
	[Export]
	public bool FaceAim { get; set; }

	/// <summary>
	/// Gets or sets how fast a jump leaves the ground, in units per second. Zero doesn't jump. A floating body doesn't
	/// jump.
	/// </summary>
	[ExportGroup("Air")]
	[Export(PropertyHint.Range, "0,2000,1,or_greater")]
	public float JumpSpeed { get; set; }

	/// <summary>
	/// Gets or sets how many times the project's default gravity the body falls by. More makes a jump shorter and
	/// quicker for the same height lost to a fall.
	/// </summary>
	[Export(PropertyHint.Range, "0,5,0.05,or_greater")]
	public float GravityScale { get; set; } = 1f;

	/// <summary>
	/// Gets or sets the share of the ground's <see cref="Acceleration"/> and <see cref="Friction"/> the body steers by
	/// in the air. 1 steers as on the ground.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")]
	public float AirControl { get; set; } = 1f;

	/// <summary>
	/// Gets or sets a value indicating whether the body keeps its speed in the air: the input only adds speed toward
	/// where it points, up to the walking speed, and nothing slows the body down, so a knockback or a jump's run-up
	/// carries it, as in an arena shooter.
	/// </summary>
	[Export]
	public bool KeepAirSpeed { get; set; }

	/// <summary>
	/// Gets or sets what shows the body, a child of it, which eases from where it was shown when the client predicting
	/// the entity puts the body right, rather than jumping with it. Unset, a correction shows at once.
	/// </summary>
	[Export]
	public Node2D? Visual { get; set; }

	/// <summary>
	/// Gets or sets how long a correction takes to ease out, in seconds.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")]
	public float CorrectionEasing { get; set; } = 0.15f;

	/// <summary>
	/// Gets or sets how far a correction may move the body, in pixels, and still ease: one that moves it further, as a
	/// respawn does, shows at once.
	/// </summary>
	[Export(PropertyHint.Range, "0,1000,1,or_greater")]
	public float CorrectionSnapDistance { get; set; } = 200f;

	/// <summary>
	/// Gets or sets the input action that moves the body toward -X.
	/// </summary>
	[ExportGroup("Move Actions")]
	[Export]
	public string MoveLeft { get; set; } = "move_left";

	/// <summary>
	/// Gets or sets the input action that moves the body toward +X.
	/// </summary>
	[Export]
	public string MoveRight { get; set; } = "move_right";

	/// <summary>
	/// Gets or sets the input action that moves the body toward -Y, in the floating motion mode.
	/// </summary>
	[Export]
	public string MoveUp { get; set; } = "move_up";

	/// <summary>
	/// Gets or sets the input action that moves the body toward +Y, in the floating motion mode.
	/// </summary>
	[Export]
	public string MoveDown { get; set; } = "move_down";

	/// <summary>
	/// Gets or sets the input action that jumps, pressed on the ground.
	/// </summary>
	[Export]
	public string Jump { get; set; } = "jump";

	/// <inheritdoc/>
	public override void _EnterTree()
	{
		base._EnterTree();

		if (Engine.IsEditorHint())
		{
			return;
		}

		_entity = GetParent() as ForgeEntity;

		if (_entity is null)
		{
			GD.PushWarning($"Forge: {Name} moves the body of its parent ForgeEntity, and its parent is not one.");
			return;
		}

		if (!ForgeEntityBridge.TryGetSpatialNode2D(_entity, out Node2D? node) || node is not CharacterBody2D body)
		{
			GD.PushWarning($"Forge: {Name} moves a CharacterBody2D, and its ForgeEntity doesn't live on one.");
			return;
		}

		_body = body;
		_speed = null;
		_reportedMissingSpeed = false;
		_grounded = body.IsOnFloor();
		_entity.Mover = this;
	}

	/// <inheritdoc/>
	public override void _Process(double delta)
	{
		base._Process(delta);

		if (_easing == Vector2.Zero || Visual is null)
		{
			return;
		}

		_easing = _easing.MoveToward(Vector2.Zero, _easingSpeed * (float)delta);
		ShowEasing();
	}

	/// <inheritdoc/>
	public override void _ExitTree()
	{
		base._ExitTree();

		if (_entity?.Mover == this)
		{
			_entity.Mover = null;
		}

		_entity = null;
		_body = null;
	}

	/// <inheritdoc/>
	public void Move(double fixedDeltaTime)
	{
		if (_entity is null || _body is null)
		{
			return;
		}

		float delta = (float)fixedDeltaTime;
		Vector2 velocity = _body.Velocity;
		bool floating = _body.MotionMode == CharacterBody2D.MotionModeEnum.Floating;

		if (!floating && !_grounded)
		{
			velocity += _gravity * GravityScale * delta;
		}

		_blockingTags ??= BlockingTags.GetTagContainer();

		if (_entity.Tags.AllTags.HasAny(_blockingTags))
		{
			velocity = floating ? Vector2.Zero : new Vector2(0f, velocity.Y);
		}
		else
		{
			float speed = ReadSpeed(_entity);

			if (floating)
			{
				NumericsVector2 move = _entity.Input?.GetVector(MoveLeft, MoveRight, MoveUp, MoveDown) ?? default;
				Vector2 target = new Vector2(move.X, move.Y) * speed;
				velocity = velocity.MoveToward(target, (target.IsZeroApprox() ? Friction : Acceleration) * delta);
			}
			else
			{
				// The walk axis alone, since a move vector cuts a diagonal to a length of 1 and holding up would slow
				// it.
				float axis = _entity.Input?.GetAxis(MoveLeft, MoveRight) ?? 0f;
				float target = axis * speed;

				if (_grounded || !KeepAirSpeed)
				{
					velocity.X = Mathf.MoveToward(
						velocity.X,
						target,
						(Mathf.IsZeroApprox(target) ? Friction : Acceleration) * (_grounded ? 1f : AirControl) * delta);
				}
				else if (!Mathf.IsZeroApprox(axis))
				{
					float direction = Mathf.Sign(axis);
					float gain = Mathf.Clamp(
						(speed * Mathf.Min(Mathf.Abs(axis), 1f)) - (velocity.X * direction),
						0f,
						Acceleration * AirControl * delta);

					velocity.X += direction * gain;
				}

				if (JumpSpeed > 0 && _grounded && _entity.Input?.WasPressed(Jump) == true)
				{
					velocity.Y = _body.UpDirection.Y * JumpSpeed;
					_grounded = false;
				}
			}

			if (FaceAim && _entity.Input?.Current is { HasAim: true } frame
				&& !new Vector2(frame.AimDirection.X, frame.AimDirection.Y).IsZeroApprox())
			{
				_body.GlobalRotation = Mathf.Atan2(frame.AimDirection.Y, frame.AimDirection.X);
			}
		}

		_body.Velocity = velocity;
		_body.MoveAndSlide();
		_grounded = _body.IsOnFloor();
	}

	/// <summary>
	/// Eases what a correction moved: <see cref="Visual"/> starts where it was shown, offset from the body, and comes
	/// back to the body over <see cref="CorrectionEasing"/>.
	/// </summary>
	/// <param name="moved">Where the body was shown before the correction, from where it is now, in global space.
	/// </param>
	public void EaseCorrection(Vector2 moved)
	{
		if (Visual is null || CorrectionEasing <= 0)
		{
			return;
		}

		if (_easing == Vector2.Zero)
		{
			_visualRest = Visual.Position;
		}

		_easing += moved;

		if (_easing.Length() > CorrectionSnapDistance)
		{
			_easing = Vector2.Zero;
		}

		_easingSpeed = _easing.Length() / CorrectionEasing;
		ShowEasing();
	}

	/// <summary>
	/// Pushes the body, adding to its velocity: a blast's knockback. One that points up lifts it off the ground, and in
	/// the air it keeps the speed. Call it from a tick, as an effect is applied, so a rollback takes it back with the
	/// tick. A client's mirror ignores it: the server's push arrives with the body.
	/// </summary>
	/// <param name="impulse">The velocity to add, in units per second.</param>
	public void Knockback(Vector2 impulse)
	{
		if (_body is null || _entity?.IsMirror != false)
		{
			return;
		}

		_body.Velocity += impulse;

		if (impulse.Dot(_body.UpDirection) > 0)
		{
			_grounded = false;
		}
	}

	/// <inheritdoc/>
	public BodyState CaptureState()
	{
		if (_body is null)
		{
			return default;
		}

		Vector2 position = _body.GlobalPosition;
		Vector2 velocity = _body.Velocity;

		return new BodyState(
			new NumericsVector3(position.X, position.Y, 0f),
			NumericsQuaternion.CreateFromAxisAngle(NumericsVector3.UnitZ, _body.GlobalRotation),
			new NumericsVector3(velocity.X, velocity.Y, 0f),
			_grounded);
	}

	/// <inheritdoc/>
	public void RestoreState(in BodyState state)
	{
		// A body already where the restore puts it, as each tick of a replay ends with, keeps the contacts its last
		// slide found, which are the ones its next slide starts from.
		if (_body is null || CaptureState() == state)
		{
			return;
		}

		var position = new Vector2(state.Position.X, state.Position.Y);
		float floorSnapLength = _body.FloorSnapLength;

		// The body's floor, wall and ceiling contacts only update as it slides, and its next slide starts from them, so
		// it slides in place to find the restored place's contacts. It doesn't snap, which could pull it down to a
		// floor it only reached later, and any nudge out of a contact is undone.
		_body.GlobalPosition = position;
		_body.GlobalRotation = 2f * Mathf.Atan2(state.Rotation.Z, state.Rotation.W);
		_body.Velocity = Vector2.Zero;
		_body.FloorSnapLength = 0f;
		_body.MoveAndSlide();
		_body.FloorSnapLength = floorSnapLength;
		_body.GlobalPosition = position;
		_body.Velocity = new Vector2(state.Velocity.X, state.Velocity.Y);
		_grounded = state.Grounded;
	}

#if TOOLS
	/// <inheritdoc/>
	public override void _ValidateProperty(Dictionary property)
	{
		StringName name = property["name"].AsStringName();

		// Suggested rather than enforced, so a name typed before its action is added to the settings is kept.
		if (name == PropertyName.MoveLeft || name == PropertyName.MoveRight || name == PropertyName.MoveUp
			|| name == PropertyName.MoveDown || name == PropertyName.Jump)
		{
			InputActionSet actions = ForgeSettings.GetInputActionSet();
			property["hint"] = (int)PropertyHint.EnumSuggestion;
			property["hint_string"] = string.Join(
				',',
				actions.Actions
					.Concat(actions.Vectors
						.SelectMany(x => new[] { x.NegativeX, x.PositiveX, x.NegativeY, x.PositiveY }))
					.Distinct());
		}
	}
#endif

	/// <inheritdoc/>
	void IKnockbackReceiver.Knockback(NumericsVector3 impulse)
	{
		Knockback(new Vector2(impulse.X, impulse.Y));
	}

	/// <inheritdoc/>
	void ICorrectionReceiver.EaseCorrection(NumericsVector3 moved)
	{
		EaseCorrection(new Vector2(moved.X, moved.Y));
	}

	private void ShowEasing()
	{
		Node2D visual = Visual!;
		visual.Position = _visualRest + (visual.TopLevel || visual.GetParent() is not Node2D parent
			? _easing
			: parent.GlobalTransform.AffineInverse().BasisXform(_easing));
	}

	private float ReadSpeed(ForgeEntity entity)
	{
		if (_speed is null && !entity.Attributes.TryGetAttribute(SpeedAttribute, out _speed))
		{
			if (!_reportedMissingSpeed)
			{
				_reportedMissingSpeed = true;
				GD.PushWarning(
					$"Forge: {Name} reads its speed from [{SpeedAttribute}], and its entity has no such attribute. " +
					"The body doesn't walk.");
			}

			return 0f;
		}

		return _speed.CurrentValue / (float)_speed.DisplayScale;
	}
}
