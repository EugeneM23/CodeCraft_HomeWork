using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class TurretsUseCaseTests
    {
        private static readonly Vector3 Size = new(0.35f, 0.25f, 0.5f);
        private static readonly Bounds Hull = new(new Vector3(0f, 0.645f, 0f), new Vector3(2.025f, 0.39f, 2.775f));

        private GameObject _tank;

        [SetUp]
        public void SetUp() => _tank = new GameObject("Tank");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_tank);

        [Test]
        public void CanFire_IntactDrivenAndNotStunned()
        {
            var tank = new Entity("Tank");
            var driver = new ReactiveVariable<IEntity>(new Entity("Driver"));
            Assert.IsTrue(TurretsUseCase.CanFire(new Health(10, 10), driver, tank));
            Assert.IsTrue(TurretsUseCase.CanFire(null, null, tank), "no health, no seat: always");
            Assert.IsFalse(TurretsUseCase.CanFire(new Health(0, 10), driver, tank), "the hull is gone");
            Assert.IsFalse(TurretsUseCase.CanFire(new Health(10, 10), new ReactiveVariable<IEntity>(), tank),
                "nobody drives");
        }

        [Test]
        public void ShownCount_ClampedToTheBoxes()
        {
            Assert.AreEqual(0, TurretsUseCase.ShownCount(-1));
            Assert.AreEqual(2, TurretsUseCase.ShownCount(2));
            Assert.AreEqual(TurretsUseCase.MAX_TURRETS, TurretsUseCase.ShownCount(7));
        }

        [Test]
        public void Damage_ScaledRounded_AtLeastOne()
        {
            Assert.AreEqual(12, TurretsUseCase.Damage(8f, 1.5f));
            Assert.AreEqual(1, TurretsUseCase.Damage(8f, 0f));
        }

        [Test]
        public void FirstShot_SpreadOverOneInterval()
        {
            Assert.AreEqual(10.04f, TurretsUseCase.FirstShot(10f, 0.12f, 0), 1e-5f);
            Assert.AreEqual(10.12f, TurretsUseCase.FirstShot(10f, 0.12f, 2), 1e-5f);
        }

        [Test]
        public void TryFire_OnlyWhenDue_ThenAnIntervalOn()
        {
            float next = 5f;
            Assert.IsFalse(TurretsUseCase.TryFire(ref next, 4.9f, 0.12f));
            Assert.AreEqual(5f, next);
            Assert.IsTrue(TurretsUseCase.TryFire(ref next, 5f, 0.12f));
            Assert.AreEqual(5.12f, next, 1e-6f);
        }

        [Test]
        public void Aim_TurnsTheBoxAtTheTarget()
        {
            TurretsUseCase.Aim(_tank.transform, Vector3.zero, new Vector3(10f, 0f, 0f), 30f);
            Assert.Less(Vector3.Angle(_tank.transform.forward, Vector3.right), 0.01f);
        }

        [Test]
        public void EjectCasing_NoField_DoesNothing() =>
            Assert.DoesNotThrow(() => TurretsUseCase.EjectCasing(null, _tank.transform, Size, null));

        [Test]
        public void Footprint_SidesAgainstTheEdges_CentreAtTheRear()
        {
            Vector3 left = TurretsUseCase.Footprint(0, Hull, Size);
            Vector3 right = TurretsUseCase.Footprint(1, Hull, Size);
            Vector3 centre = TurretsUseCase.Footprint(2, Hull, Size);
            Assert.AreEqual(Hull.min.x + Size.x * 0.5f + 0.02f, left.x, 1e-5f);
            Assert.AreEqual(Hull.max.x - Size.x * 0.5f - 0.02f, right.x, 1e-5f);
            Assert.AreEqual(Hull.center.x, centre.x, 1e-5f);
            Assert.AreEqual(Hull.min.z + Size.z * 0.5f + 0.05f, centre.z, 1e-5f);
            Assert.AreEqual(centre.z + 0.1f, left.z, 1e-5f);
        }

        [Test]
        public void SpawnMount_HiddenBoxOnTheDeck_WithAMuzzleInFront_NoCollider()
        {
            GameObject mount = TurretsUseCase.SpawnMount(2, _tank.transform, _tank.transform, null, Hull, Size, null,
                out Transform muzzle);
            Assert.IsFalse(mount.activeSelf);
            Assert.AreEqual(_tank.transform, mount.transform.parent);
            Assert.AreEqual(Hull.max.y + Size.y * 0.5f, mount.transform.localPosition.y, 1e-5f, "flush on the deck");
            Assert.AreEqual(mount.transform, muzzle.parent);
            Assert.Greater(muzzle.localPosition.z, Size.z * 0.5f);
            Assert.IsNull(mount.GetComponentInChildren<Collider>(true));
        }

        [Test]
        public void MakeWeapon_CarriesTheBulletDamageMuzzleAndOwner()
        {
            var tank = new Entity("Tank");
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(_tank.transform);
            var bullet = new GameObject("Bullet").AddComponent<MonoEntity>();
            bullet.transform.SetParent(_tank.transform);
            var damage = new ReactiveInt(7);
            IEntity weapon = TurretsUseCase.MakeWeapon(tank, _tank.transform, muzzle, bullet, damage, 2f,
                new Collider[0]);
            Assert.AreSame(bullet, weapon.GetBulletPrefab());
            Assert.AreSame(damage, weapon.GetDamage());
            Assert.AreEqual(2f, weapon.GetSpread().Value);
            Assert.AreSame(muzzle, weapon.GetFirePoint());
            Assert.AreSame(tank, weapon.GetWeaponOwner());
            Assert.IsFalse(weapon.HasShooterColliders(), "no hull colliders: none to pass");
        }

        [Test]
        public void FindBulletPrefab_NoGuns_None() => Assert.IsNull(TurretsUseCase.FindBulletPrefab(new Entity("Tank")));

        [Test]
        public void HullColliders_OnlySolidEnabledOnes()
        {
            _tank.AddComponent<Rigidbody>();
            BoxCollider solid = _tank.AddComponent<BoxCollider>();
            BoxCollider trigger = _tank.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            Collider[] colliders = TurretsUseCase.HullColliders(_tank.transform);
            Assert.AreEqual(1, colliders.Length);
            Assert.AreSame(solid, colliders[0]);
        }

        [Test]
        public void HullBounds_TheLargestBox_ElseTheTigers()
        {
            Assert.AreEqual(Hull.center, TurretsUseCase.HullBounds(_tank.transform).center, "no boxes: the Tiger's");

            BoxCollider big = _tank.AddComponent<BoxCollider>();
            big.size = new Vector3(3f, 1f, 6f);
            BoxCollider small = _tank.AddComponent<BoxCollider>();
            small.size = Vector3.one;
            Bounds bounds = TurretsUseCase.HullBounds(_tank.transform);
            Assert.AreEqual(3f, bounds.size.x, 1e-4f);
            Assert.AreEqual(6f, bounds.size.z, 1e-4f);
        }

        [Test]
        public void DeckTop_RaisedByALowDetailUnderTheBox()
        {
            float hullTop = Hull.max.y;
            Assert.AreEqual(hullTop, TurretsUseCase.DeckTop(_tank.transform, _tank.transform, null, hullTop,
                Vector3.zero, Size), "a bare deck");

            GameObject grille = GameObject.CreatePrimitive(PrimitiveType.Cube);
            grille.transform.SetParent(_tank.transform, false);
            grille.transform.localScale = new Vector3(1f, 0.1f, 1f);
            grille.transform.localPosition = new Vector3(0f, hullTop + 0.05f, 0f);
            Assert.AreEqual(hullTop + 0.1f, TurretsUseCase.DeckTop(_tank.transform, _tank.transform, null, hullTop,
                Vector3.zero, Size), 1e-4f);
        }

        [Test]
        public void HullMaterial_FromAMeshRenderer_ElseNone()
        {
            var tank = new Entity("Tank");
            Assert.IsNull(TurretsUseCase.HullMaterial(tank, _tank.transform));

            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.transform.SetParent(_tank.transform, false);
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            try
            {
                part.GetComponent<MeshRenderer>().sharedMaterial = material;
                Assert.AreSame(material, TurretsUseCase.HullMaterial(tank, _tank.transform));
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }
    }
}
