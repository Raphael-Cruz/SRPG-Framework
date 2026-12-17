using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// This class corresponds to the 3rd person camera features.
public class ThirdPersonOrbitCamBasic : MonoBehaviour 
{
	public Transform player;                                           // Player's reference.
	public Vector3 pivotOffset = new Vector3(0.0f, 1.7f,  0.0f);       // Offset to repoint the camera.
	public Vector3 camOffset   = new Vector3(0.0f, 0.0f, -3.0f);       // Offset to relocate the camera related to the player position.
	public float smooth = 10f;                                         // Speed of camera responsiveness.
	public float horizontalAimingSpeed = 6f;                           // Horizontal turn speed.
	public float verticalAimingSpeed = 6f;                             // Vertical turn speed.
	public float maxVerticalAngle = 30f;                               // Camera max clamp angle. 
	public float minVerticalAngle = -60f;                              // Camera min clamp angle.

	// ------------------------------------------------------------------
	// SIDE VIEW (2D-style, low FOV). When ON the mouse orbit is off: the camera follows the player from the
	// side at a fixed angle, and CameraZone boxes in the map change that angle smoothly.
	// Angles: Yaw 0 = camera on the -Z side looking toward +Z (the player scrolls along X).
	// ------------------------------------------------------------------
	[System.Serializable]
	public class SideViewPreset
	{
		[Tooltip("Giro da camera no eixo Y. 0 = olha para +Z (personagem anda em X). 90 = olha para -X, etc.")]
		public float yaw = 0f;
		[Tooltip("Inclinacao (eixo X). 0 = horizontal, 15 = levemente de cima.")]
		public float pitch = 12f;
		[Tooltip("Distancia da camera ate o personagem. Com FOV baixo precisa ser maior.")]
		public float distance = 14f;
		[Tooltip("Altura do ponto que a camera mira (a partir dos pes).")]
		public float height = 1.6f;
		[Tooltip("Deslocamento lateral do personagem na tela (+ = personagem vai para a esquerda).")]
		public float lateralOffset = 0f;
		[Tooltip("Campo de visao. Baixo = visual mais 2D.")]
		public float fov = 28f;
		[Tooltip("Segundos para chegar neste preset (usado quando a camera ENTRA nele).")]
		public float blendTime = 1f;
	}

	// ------------------------------------------------------------------
	// CAMERA STYLE. Zones = the camera zones of the map decide the view (fixed points, side view, behind the back):
	// used indoors (War Room, interiors). FreeOrbit = a free third-person camera turned with the mouse / right stick:
	// used in the open city (Kirkestrand, Industrial). The district the player is in sets it (ExplorationDistrict).
	// In FreeOrbit the camera zones are ignored, except the ones marked "Use In Free Camera".
	// ------------------------------------------------------------------
	public enum Style { Zones, FreeOrbit }

	[System.Serializable]
	public class FreeOrbitSettings
	{
		[Tooltip("Distancia normal da camera ate o personagem (m).")]
		public float distance = 3.6f;
		[Tooltip("Zoom com a roda do mouse: mais perto / mais longe (m).")]
		public float minDistance = 1.8f, maxDistance = 6f;
		[Tooltip("Altura do ponto que a camera mira (a partir dos pes).")]
		public float pivotHeight = 1.55f;
		[Tooltip("Deslocamento por cima do ombro (+ = personagem um pouco a esquerda da tela).")]
		public float shoulder = 0.35f;
		[Tooltip("Inclinacao minima / maxima (graus). Negativo = camera embaixo olhando para cima.")]
		public float minPitch = -30f, maxPitch = 65f;
		[Tooltip("Inclinacao ao entrar no modo livre.")]
		public float startPitch = 14f;
		[Tooltip("Graus por pixel do mouse.")]
		public float mouseSensitivity = 0.07f;
		[Tooltip("Graus por segundo com o analogico direito no fim do curso.")]
		public float stickSpeed = 120f;
		[Tooltip("Suavidade do giro (segundos): a camera chega ao angulo pedido com um leve amortecimento, sem trancos.")]
		public float lookSmoothTime = 0.06f;
		public bool invertY = false;
		public float fov = 55f;
		[Tooltip("Segundos sem mexer na camera para ela voltar devagar para as costas do personagem enquanto ele anda. 0 = nunca.")]
		public float recenterDelay = 2.2f;
		[Tooltip("Velocidade dessa volta (graus por segundo).")]
		public float recenterSpeed = 60f;
		[Tooltip("Raio da colisao da camera com paredes (m).")]
		public float collisionRadius = 0.22f;
		[Tooltip("Suavidade da altura (escadas, degraus) em segundos.")]
		public float heightSmoothTime = 0.12f;
		[Tooltip("Prende e esconde o cursor do mouse enquanto o jogador explora (solta em janelas e dialogos).")]
		public bool lockCursor = true;
	}

	[Header("Camera style")]
	public Style style = Style.Zones;
	public FreeOrbitSettings free = new FreeOrbitSettings();

	[Header("Side View (2D-style)")]
	public bool sideView = true;
	public SideViewPreset defaultPreset = new SideViewPreset();
	[Tooltip("Opcional: quanto a camera se adianta na direcao em que o personagem anda. 0 = a camera so segue o personagem (recomendado).")]
	public float lookAheadDistance = 0f;
	[Tooltip("Suavidade do seguimento (segundos). Menor = mais colada.")]
	public float followSmoothTime = 0.15f;

	private readonly List<CameraZone> zones = new List<CameraZone>();
	private bool sideInitialized;
	private float cYaw, cPitch, cDistance, cHeight, cLateral, cFov, lookAheadCurrent;
	private Vector3 sideVelocity;
	private Rigidbody playerBody;

	// CameraZone calls these when the player enters / leaves it. The last zone entered wins.
	// A zone whose view STAYS after the player leaves it (third person camera) keeps control until the next
	// camera zone is entered.
	private CameraZone stickyZone;

	// Goes up every time the camera view changes (a zone entered or left). PlayerController uses it to keep the walking
	// direction across a camera cut.
	public int ViewChangeId { get; private set; }

	public void EnterZone(CameraZone zone)
	{
		ViewChangeId++;
		zones.Remove(zone);
		zones.Add(zone);

		if (stickyZone != zone) stickyZone = null; // a new camera change ends the sticky one
	}

	public void ExitZone(CameraZone zone)
	{
		ViewChangeId++;
		bool wasActive = zones.Count > 0 && zones[zones.Count - 1] == zone;
		zones.Remove(zone);

		if (wasActive && zone != null && zone.StaysAfterExit) stickyZone = zone;
	}

	private bool wasFixed;
	private float returnUntil;

	// Fixed camera (old Resident Evil style): the camera stays at the zone's point, and (optionally) turns to
	// keep looking at the player.
	private void FixedPointUpdate(CameraZone zone)
	{
		SideViewPreset t = zone.Preset;
		Transform point = zone.FixedPoint;

		if (!sideInitialized)
		{
			sideInitialized = true;
			playerBody = player.GetComponent<Rigidbody>();
			cFov = cam.GetComponent<Camera>().fieldOfView;
			cam.position = point.position;
			cam.rotation = point.rotation;
		}

		float k = 1f - Mathf.Exp(-4f / Mathf.Max(0.05f, t.blendTime) * Time.deltaTime);

		Quaternion targetRotation = point.rotation;
		float rotationK = k;

		if (zone.LookAtPlayer)
		{
			Vector3 look = player.position + Vector3.up * zone.LookAtHeight - point.position;
			if (look.sqrMagnitude > 0.0001f) targetRotation = Quaternion.LookRotation(look);

			// Tracking the player must be quick; only the entry blend is slow.
			rotationK = Mathf.Max(k, 1f - Mathf.Exp(-zone.TrackingSpeed * Time.deltaTime));
		}

		cam.position = Vector3.Lerp(cam.position, point.position, k);
		cam.rotation = Quaternion.Slerp(cam.rotation, targetRotation, rotationK);

		cFov = Mathf.Lerp(cFov, t.fov, k);
		cam.GetComponent<Camera>().fieldOfView = cFov;

		sideVelocity = Vector3.zero;
		wasFixed = true;
	}

	private CameraZone tpZone;
	private float tpYaw;
	private float tpEnterUntil;
	private float tpTargetYaw;       // where the camera turns to (behind the player's back)
	private float tpYawVelocity;
	private float tpAgainstFor;      // how long the player has been walking towards the camera

	// Third person: the camera sits close behind the player's back and follows him until the next camera change.
	private void ThirdPersonUpdate(CameraZone zone)
	{
		CameraZone.ThirdPersonSettings tp = zone.ThirdPerson;
		SideViewPreset t = zone.Preset;

		if (!sideInitialized)
		{
			sideInitialized = true;
			playerBody = player.GetComponent<Rigidbody>();
			cFov = cam.GetComponent<Camera>().fieldOfView;
		}

		// Entering this view: start behind the way the player is facing right now.
		if (tpZone != zone)
		{
			tpZone = zone;
			tpYaw = tpTargetYaw = player.eulerAngles.y;
			tpYawVelocity = 0f; tpAgainstFor = 0f;
			tpEnterUntil = Time.time + t.blendTime;
		}

		if (tp.rotateWithPlayer)
			tpYaw = tpTargetYaw = Mathf.MoveTowardsAngle(tpYaw, player.eulerAngles.y, tp.turnSpeed * Time.deltaTime);
		else if (tp.turnAroundWithPlayer)
		{
			// he turned back and keeps walking towards the camera: the camera swings round to his back again
			Vector3 move = playerBody != null ? playerBody.linearVelocity : Vector3.zero;
			move.y = 0f;
			if (move.magnitude > 1f)
			{
				float moveYaw = Mathf.Atan2(move.x, move.z) * Mathf.Rad2Deg;
				if (Mathf.Abs(Mathf.DeltaAngle(moveYaw, tpTargetYaw)) > tp.turnAroundAngle) tpAgainstFor += Time.deltaTime;
				else tpAgainstFor = 0f;
				if (tpAgainstFor >= tp.turnAroundDelay)
				{
					tpTargetYaw = moveYaw;
					tpAgainstFor = 0f;
					ViewChangeId++;      // the player keeps walking the same way while the key is held
				}
			}
			else tpAgainstFor = 0f;
			tpYaw = Mathf.SmoothDampAngle(tpYaw, tpTargetYaw, ref tpYawVelocity, Mathf.Max(0.05f, tp.turnAroundTime * 0.35f));
		}

		float k = 1f - Mathf.Exp(-4f / Mathf.Max(0.05f, t.blendTime) * Time.deltaTime);
		bool entering = Time.time < tpEnterUntil;

		Quaternion yaw = Quaternion.Euler(0f, tpYaw, 0f);
		Vector3 desired = player.position + yaw * new Vector3(tp.lateral, tp.height, -tp.distance);
		Vector3 lookTarget = player.position + Vector3.up * tp.lookAtHeight;
		Vector3 toLook = lookTarget - desired;
		Quaternion targetRotation = toLook.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toLook) : cam.rotation;

		float smoothTime = entering ? Mathf.Max(followSmoothTime, t.blendTime * 0.4f) : Mathf.Max(0.01f, tp.followSmoothTime);
		cam.position = Vector3.SmoothDamp(cam.position, desired, ref sideVelocity, smoothTime);
		cam.rotation = entering ? Quaternion.Slerp(cam.rotation, targetRotation, k) : targetRotation;

		cFov = Mathf.Lerp(cFov, t.fov, k);
		cam.GetComponent<Camera>().fieldOfView = cFov;

		wasFixed = true; // leaving this view glides back instead of snapping
	}

	private float lastAlignedYaw = float.NaN;

	// The zone's yaw squared to the road the player is on (RoadBounds direction): the closest of along the road,
	// side-on, or the other two, to the yaw the zone was designed with.
	private float AlignedYaw(CameraZone zone, float zoneYaw)
	{
		float result = zoneYaw;
		if (zone != null && zone.AlignWithRoad && RoadBounds.DirectionAt(player.position, out float roadYaw))
		{
			float best = float.MaxValue;
			for (int i = 0; i < 4; i++)
			{
				float candidate = roadYaw + 90f * i;
				float diff = Mathf.Abs(Mathf.DeltaAngle(candidate, zoneYaw));
				if (diff < best) { best = diff; result = zoneYaw + Mathf.DeltaAngle(zoneYaw, candidate); }
			}
		}
		// a clear turn of the view: the player keeps walking the same way while the key is held
		if (!float.IsNaN(lastAlignedYaw) && Mathf.Abs(Mathf.DeltaAngle(lastAlignedYaw, result)) > 10f) ViewChangeId++;
		lastAlignedYaw = result;
		return result;
	}

	private void SideViewUpdate()
	{
		// The zone the player is in, else the one that stays (third person) until the next change.
		CameraZone activeZone = zones.Count > 0 ? zones[zones.Count - 1] : stickyZone;

		if (activeZone != null && activeZone.IsThirdPerson)
		{
			ThirdPersonUpdate(activeZone);
			return;
		}

		tpZone = null;

		if (activeZone != null && activeZone.IsFixed)
		{
			FixedPointUpdate(activeZone);
			return;
		}
		SideViewPreset t = activeZone != null ? activeZone.Preset : defaultPreset;

		bool first = !sideInitialized;
		if (first)
		{
			cYaw = t.yaw; cPitch = t.pitch; cDistance = t.distance; cHeight = t.height; cLateral = t.lateralOffset; cFov = t.fov;
			sideInitialized = true;
			playerBody = player.GetComponent<Rigidbody>();
		}

		// Exponential approach: reaches the preset in about blendTime seconds.
		float k = 1f - Mathf.Exp(-4f / Mathf.Max(0.05f, t.blendTime) * Time.deltaTime);
		cYaw = Mathf.LerpAngle(cYaw, AlignedYaw(activeZone, t.yaw), k);
		cPitch = Mathf.Lerp(cPitch, t.pitch, k);
		cDistance = Mathf.Lerp(cDistance, t.distance, k);
		cHeight = Mathf.Lerp(cHeight, t.height, k);
		cLateral = Mathf.Lerp(cLateral, t.lateralOffset, k);
		cFov = Mathf.Lerp(cFov, t.fov, k);

		Quaternion rotation = Quaternion.Euler(cPitch, cYaw, 0f);
		Vector3 right = rotation * Vector3.right;

		// Look a little ahead of where the player is walking (sideways on screen only).
		float sideSpeed = playerBody != null ? Vector3.Dot(playerBody.linearVelocity, right) : 0f;
		lookAheadCurrent = Mathf.Lerp(lookAheadCurrent, Mathf.Clamp(sideSpeed / 3f, -1f, 1f) * lookAheadDistance, 2f * Time.deltaTime);

		Vector3 focus = player.position + Vector3.up * cHeight + right * (cLateral + lookAheadCurrent);
		Vector3 desired = focus - rotation * Vector3.forward * cDistance;

		// Coming back from a fixed camera: glide back instead of snapping.
		if (wasFixed)
		{
			wasFixed = false;
			returnUntil = Time.time + t.blendTime;
			cYaw = cam.eulerAngles.y; cPitch = Mathf.Clamp(Mathf.DeltaAngle(0f, cam.eulerAngles.x), -89f, 89f);
		}

		bool returning = Time.time < returnUntil;
		float smoothTime = returning ? Mathf.Max(followSmoothTime, t.blendTime * 0.4f) : followSmoothTime;

		cam.position = first ? desired : Vector3.SmoothDamp(cam.position, desired, ref sideVelocity, Mathf.Max(0.01f, smoothTime));
		cam.rotation = returning ? Quaternion.Slerp(cam.rotation, rotation, k) : rotation;
		cam.GetComponent<Camera>().fieldOfView = cFov;

		angleH = cYaw;
	}

	private float angleH = 0;                                          // Float to store camera horizontal angle related to mouse movement.
	private float angleV = 0;                                          // Float to store camera vertical angle related to mouse movement.
	private Transform cam;                                             // This transform.
	private Vector3 smoothPivotOffset;                                 // Camera current pivot offset on interpolation.
	private Vector3 smoothCamOffset;                                   // Camera current offset on interpolation.
	private Vector3 targetPivotOffset;                                 // Camera pivot offset target to interpolate.
	private Vector3 targetCamOffset;                                   // Camera offset target to interpolate.
	private float defaultFOV;                                          // Default camera Field of View.
	private float targetFOV;                                           // Target camera Field of View.
	private float targetMaxVerticalAngle;                              // Custom camera max vertical clamp angle.
	private bool isCustomOffset;                                       // Boolean to determine whether or not a custom camera offset is being used.

	// Get the camera horizontal angle.
	public float GetH => angleH;

	void Awake()
	{
		// Reference to the camera transform.
		cam = transform;

		// Objects between the camera and the player fade out (side view / camera zones).
		if (GetComponent<CameraOcclusionFader>() == null)
			gameObject.AddComponent<CameraOcclusionFader>();

		// Set camera default position.
		cam.position = player.position + Quaternion.identity * pivotOffset + Quaternion.identity * camOffset;
		cam.rotation = Quaternion.identity;

		// Set up references and default values.
		smoothPivotOffset = pivotOffset;
		smoothCamOffset = camOffset;
		defaultFOV = cam.GetComponent<Camera>().fieldOfView;
		angleH = player.eulerAngles.y;

		ResetTargetOffsets ();
		ResetFOV ();
		ResetMaxVerticalAngle();

		// Check for no vertical offset.
		if (camOffset.y > 0)
			Debug.LogWarning("Vertical Cam Offset (Y) will be ignored during collisions!\n" +
				"It is recommended to set all vertical offset in Pivot Offset.");
	}

	void Update()
	{
		if (sideView) return; // the side view runs in LateUpdate, after the player has moved

		// Get look movement to orbit the camera.
		// NOTE: was Input.GetAxis("Mouse X"/"Mouse Y")
		Vector2 look = Vector2.zero;
		if (InputManager.Instance != null)
		{
			look = InputManager.Instance.LookInput;
		}
		
		angleH += Mathf.Clamp(look.x, -1, 1) * horizontalAimingSpeed;
		angleV += Mathf.Clamp(look.y, -1, 1) * verticalAimingSpeed;

		// Set vertical movement limit.
		angleV = Mathf.Clamp(angleV, minVerticalAngle, targetMaxVerticalAngle);

		// Set camera orientation.
		Quaternion camYRotation = Quaternion.Euler(0, angleH, 0);
		Quaternion aimRotation = Quaternion.Euler(-angleV, angleH, 0);
		cam.rotation = aimRotation;

		// Set FOV.
		cam.GetComponent<Camera>().fieldOfView = Mathf.Lerp (cam.GetComponent<Camera>().fieldOfView, targetFOV,  Time.deltaTime);

		// Test for collision with the environment based on current camera position.
		Vector3 baseTempPosition = player.position + camYRotation * targetPivotOffset;
		Vector3 noCollisionOffset = targetCamOffset;
		while (noCollisionOffset.magnitude >= 0.2f)
		{
			if (DoubleViewingPosCheck(baseTempPosition + aimRotation * noCollisionOffset))
				break;
			noCollisionOffset -= noCollisionOffset.normalized * 0.2f;
		}
		if (noCollisionOffset.magnitude < 0.2f)
			noCollisionOffset = Vector3.zero;

		// No intermediate position for custom offsets, go to 1st person.
		bool customOffsetCollision = isCustomOffset && noCollisionOffset.sqrMagnitude < targetCamOffset.sqrMagnitude;

		// Reposition the camera.
		smoothPivotOffset = Vector3.Lerp(smoothPivotOffset, customOffsetCollision ? pivotOffset : targetPivotOffset, smooth * Time.deltaTime);
		smoothCamOffset = Vector3.Lerp(smoothCamOffset, customOffsetCollision ? Vector3.zero : noCollisionOffset, smooth * Time.deltaTime);

		cam.position =  player.position + camYRotation * smoothPivotOffset + aimRotation * smoothCamOffset;
	}

	// After the player's movement of this frame, so the camera never reacts to it with a delay or a jump.
	void LateUpdate()
	{
		if (!sideView) return;
		UpdateCursor();
		if (Time.unscaledTime < snapUntil) { SnapNow(); return; }
		if (FreeActive()) { FreeOrbitUpdate(false); return; }
		freeInitialized = false;
		SideViewUpdate();
	}

	void OnDisable()
	{
		// a cutscene / battle takes the camera: give the mouse back
		if (cursorLocked) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; cursorLocked = false; }
	}

	/// <summary>Switches between the zone cameras and the free third-person camera (called by the district).</summary>
	public void SetStyle(Style newStyle)
	{
		if (style == newStyle) return;
		style = newStyle;
		freeInitialized = false;
		ViewChangeId++;
	}

	// ---- free third-person camera

	private bool freeInitialized;
	private float freeYawTarget, freePitchTarget, freeYawVel, freePitchVel;
	private float freeYaw, freePitch, freeDistance, freeCurrentDistance, freeLastLook, freePivotYVel;
	private Vector3 freePivot;
	private bool cursorLocked;

	// the free camera runs unless a zone marked for it takes over (a special view in the open city)
	private bool FreeActive()
	{
		if (style != Style.FreeOrbit) return false;
		CameraZone activeZone = zones.Count > 0 ? zones[zones.Count - 1] : null;
		return activeZone == null || !activeZone.UseInFreeCamera;
	}

	private static bool PlayerBusy()
	{
		return UIFocus.Blocked || (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive);
	}

	private void UpdateCursor()
	{
		bool want = style == Style.FreeOrbit && free.lockCursor && FreeActive() && !UIFocus.AnyOpen
			&& !(DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) && Application.isFocused;
		if (want == cursorLocked) return;
		cursorLocked = want;
		Cursor.lockState = want ? CursorLockMode.Locked : CursorLockMode.None;
		Cursor.visible = !want;
	}

	private void FreeOrbitUpdate(bool snap)
	{
		Camera c = cam.GetComponent<Camera>();
		if (playerBody == null) playerBody = player.GetComponent<Rigidbody>();
		Vector3 target = player.position + Vector3.up * free.pivotHeight;
		if (!freeInitialized || snap)
		{
			if (!freeInitialized || snap) { freeYaw = freeYawTarget = player.eulerAngles.y; freePitch = freePitchTarget = free.startPitch; freeYawVel = freePitchVel = 0f; }
			if (!freeInitialized) freeDistance = free.distance;
			freeCurrentDistance = freeDistance;
			freePivot = target; freePivotYVel = 0f;
			freeLastLook = Time.time;
			freeInitialized = true;
			snap = true;
		}

		// look: mouse (pixels) and right stick (rate)
		if (!PlayerBusy())
		{
			Vector2 look = Vector2.zero;
			if (Mouse.current != null && cursorLocked) look += Mouse.current.delta.ReadValue() * free.mouseSensitivity;
			if (Gamepad.current != null)
			{
				Vector2 stick = Gamepad.current.rightStick.ReadValue();
				if (stick.sqrMagnitude > 0.02f) look += stick * free.stickSpeed * Time.deltaTime;
			}
			if (look.sqrMagnitude > 0.0001f) freeLastLook = Time.time;
			freeYawTarget += look.x;
			freePitchTarget += (free.invertY ? look.y : -look.y);
			// zoom: mouse wheel
			if (Mouse.current != null)
			{
				float wheel = Mouse.current.scroll.ReadValue().y;
				if (Mathf.Abs(wheel) > 0.01f) freeDistance = Mathf.Clamp(freeDistance - Mathf.Sign(wheel) * 0.4f, free.minDistance, free.maxDistance);
			}
		}
		freePitchTarget = Mathf.Clamp(freePitchTarget, free.minPitch, free.maxPitch);

		// walking on without touching the camera: it drifts back behind his back (not when he walks towards it)
		if (free.recenterDelay > 0f && Time.time - freeLastLook > free.recenterDelay && playerBody != null)
		{
			Vector3 v = playerBody.linearVelocity; v.y = 0f;
			if (v.magnitude > 1.5f)
			{
				float moveYaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
				if (Mathf.Abs(Mathf.DeltaAngle(freeYaw, moveYaw)) < 60f)   // walking away from it, not sideways
					freeYawTarget = Mathf.MoveTowardsAngle(freeYawTarget, moveYaw, free.recenterSpeed * Time.deltaTime);
			}
		}
		if (snap) { freeYaw = freeYawTarget; freePitch = freePitchTarget; }
		else
		{
			freeYaw = Mathf.SmoothDampAngle(freeYaw, freeYawTarget, ref freeYawVel, Mathf.Max(0.001f, free.lookSmoothTime));
			freePitch = Mathf.SmoothDamp(freePitch, freePitchTarget, ref freePitchVel, Mathf.Max(0.001f, free.lookSmoothTime));
		}

		// the pivot follows at once sideways, softly up and down (steps, stairs)
		if (snap) freePivot = target;
		else
		{
			freePivot.x = target.x; freePivot.z = target.z;
			freePivot.y = Mathf.SmoothDamp(freePivot.y, target.y, ref freePivotYVel, Mathf.Max(0.01f, free.heightSmoothTime));
		}

		Quaternion rot = Quaternion.Euler(freePitch, freeYaw, 0f);
		Vector3 origin = freePivot + rot * Vector3.right * free.shoulder;
		Vector3 back = -(rot * Vector3.forward);

		// walls between the pivot and the camera: come in at once, go back out softly
		float allowed = freeDistance;
		Vector3 fromPivot = origin - freePivot;
		float sideClear = fromPivot.magnitude;
		if (sideClear > 0.001f && Physics.SphereCast(freePivot, free.collisionRadius, fromPivot / sideClear, out RaycastHit sideHit, sideClear, ~0, QueryTriggerInteraction.Ignore) && !sideHit.transform.IsChildOf(player))
			origin = freePivot + fromPivot / sideClear * Mathf.Max(0f, sideHit.distance - 0.05f);
		foreach (RaycastHit hit in Physics.SphereCastAll(origin, free.collisionRadius, back, freeDistance, ~0, QueryTriggerInteraction.Ignore))
		{
			if (hit.transform.IsChildOf(player) || hit.transform == transform || hit.distance <= 0f) continue;
			allowed = Mathf.Min(allowed, Mathf.Max(0.3f, hit.distance - 0.08f));
		}
		if (snap || allowed < freeCurrentDistance) freeCurrentDistance = allowed;
		else freeCurrentDistance = Mathf.MoveTowards(freeCurrentDistance, allowed, 3f * Time.deltaTime);

		cam.position = origin + back * freeCurrentDistance;
		cam.rotation = rot;
		cFov = snap ? free.fov : Mathf.Lerp(c.fieldOfView, free.fov, 1f - Mathf.Exp(-4f * Time.deltaTime));
		c.fieldOfView = cFov;
		angleH = freeYaw;
		wasFixed = true;    // leaving the free camera for a zone view glides instead of snapping
	}

	// ---- cuts: behind a black screen the camera goes straight to where it belongs (no glide across the map)

	private float snapUntil = -1f;

	/// <summary>For the next seconds (real time) the camera jumps to its place every frame instead of gliding
	/// there - e.g. while a door's black screen is up and the player was moved far away.</summary>
	public void SnapFor(float seconds)
	{
		snapUntil = Mathf.Max(snapUntil, Time.unscaledTime + seconds);
		SnapNow();
	}

	/// <summary>The camera at its final place for the current view, at once.</summary>
	public void SnapNow()
	{
		if (cam == null || player == null) return;
		if (FreeActive()) { FreeOrbitUpdate(true); return; }
		CameraZone activeZone = zones.Count > 0 ? zones[zones.Count - 1] : stickyZone;
		// clear every glide: the next update starts from rest
		sideVelocity = Vector3.zero; wasFixed = false; returnUntil = 0f; tpEnterUntil = 0f; tpYawVelocity = 0f; lookAheadCurrent = 0f;
		sideInitialized = true;
		if (playerBody == null) playerBody = player.GetComponent<Rigidbody>();
		Camera c = cam.GetComponent<Camera>();
		if (activeZone != null && activeZone.IsThirdPerson)
		{
			CameraZone.ThirdPersonSettings tp = activeZone.ThirdPerson;
			tpZone = activeZone; tpYaw = tpTargetYaw = player.eulerAngles.y;
			Vector3 desired = player.position + Quaternion.Euler(0f, tpYaw, 0f) * new Vector3(tp.lateral, tp.height, -tp.distance);
			Vector3 look = player.position + Vector3.up * tp.lookAtHeight - desired;
			cam.position = desired;
			if (look.sqrMagnitude > 0.0001f) cam.rotation = Quaternion.LookRotation(look);
			cFov = activeZone.Preset.fov; c.fieldOfView = cFov;
			wasFixed = true;   // (third person keeps this so leaving it glides; harmless here)
			return;
		}
		if (activeZone != null && activeZone.IsFixed)
		{
			Transform point = activeZone.FixedPoint;
			cam.position = point.position;
			Vector3 look = player.position + Vector3.up * activeZone.LookAtHeight - point.position;
			cam.rotation = activeZone.LookAtPlayer && look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look) : point.rotation;
			cFov = activeZone.Preset.fov; c.fieldOfView = cFov;
			wasFixed = true;
			return;
		}
		tpZone = null;
		SideViewPreset t = activeZone != null ? activeZone.Preset : defaultPreset;
		cYaw = AlignedYaw(activeZone, t.yaw); cPitch = t.pitch; cDistance = t.distance; cHeight = t.height; cLateral = t.lateralOffset; cFov = t.fov;
		Quaternion rotation = Quaternion.Euler(cPitch, cYaw, 0f);
		Vector3 focus = player.position + Vector3.up * cHeight + rotation * Vector3.right * cLateral;
		cam.position = focus - rotation * Vector3.forward * cDistance;
		cam.rotation = rotation;
		c.fieldOfView = cFov;
		angleH = cYaw;
	}

	// Set camera offsets to custom values.
	public void SetTargetOffsets(Vector3 newPivotOffset, Vector3 newCamOffset)
	{
		targetPivotOffset = newPivotOffset;
		targetCamOffset = newCamOffset;
		isCustomOffset = true;
	}

	// Reset camera offsets to default values.
	public void ResetTargetOffsets()
	{
		targetPivotOffset = pivotOffset;
		targetCamOffset = camOffset;
		isCustomOffset = false;
	}

	// Reset the camera vertical offset.
	public void ResetYCamOffset()
	{
		targetCamOffset.y = camOffset.y;
	}

	// Set camera vertical offset.
	public void SetYCamOffset(float y)
	{
		targetCamOffset.y = y;
	}

	// Set camera horizontal offset.
	public void SetXCamOffset(float x)
	{
		targetCamOffset.x = x;
	}

	// Set custom Field of View.
	public void SetFOV(float customFOV)
	{
		if (sideView) return; // the side view owns the FOV (sprint FOV would break the 2D look)
		this.targetFOV = customFOV;
	}

	// Reset Field of View to default value.
	public void ResetFOV()
	{
		this.targetFOV = defaultFOV;
	}

	// Set max vertical camera rotation angle.
	public void SetMaxVerticalAngle(float angle)
	{
		this.targetMaxVerticalAngle = angle;
	}

	// Reset max vertical camera rotation angle to default value.
	public void ResetMaxVerticalAngle()
	{
		this.targetMaxVerticalAngle = maxVerticalAngle;
	}

	// Double check for collisions: concave objects doesn't detect hit from outside, so cast in both directions.
	bool DoubleViewingPosCheck(Vector3 checkPos)
	{
		return ViewingPosCheck (checkPos) && ReverseViewingPosCheck (checkPos);
	}

	// Check for collision from camera to player.
	bool ViewingPosCheck (Vector3 checkPos)
	{
		// Cast target and direction.
		Vector3 target = player.position + pivotOffset;
		Vector3 direction = target - checkPos;
		// If a raycast from the check position to the player hits something...
		if (Physics.SphereCast(checkPos, 0.2f, direction, out RaycastHit hit, direction.magnitude))
		{
			// ... if it is not the player...
			if(hit.transform != player && !hit.transform.GetComponent<Collider>().isTrigger)
			{
				// This position isn't appropriate.
				return false;
			}
		}
		// If we haven't hit anything or we've hit the player, this is an appropriate position.
		return true;
	}

	// Check for collision from player to camera.
	bool ReverseViewingPosCheck(Vector3 checkPos)
	{
		// Cast origin and direction.
		Vector3 origin = player.position + pivotOffset;
		Vector3 direction = checkPos - origin;
		if (Physics.SphereCast(origin, 0.2f, direction, out RaycastHit hit, direction.magnitude))
		{
			if(hit.transform != player && hit.transform != transform && !hit.transform.GetComponent<Collider>().isTrigger)
			{
				return false;
			}
		}
		return true;
	}

	// Get camera magnitude.
	public float GetCurrentPivotMagnitude(Vector3 finalPivotOffset)
	{
		return Mathf.Abs ((finalPivotOffset - smoothPivotOffset).magnitude);
	}
}