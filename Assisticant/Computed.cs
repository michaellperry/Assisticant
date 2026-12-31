/**********************************************************************
 * 
 * Update Controls .NET
 * Copyright 2010 Michael L Perry
 * MIT License
 * 
 * http://updatecontrols.net
 * http://www.codeplex.com/updatecontrols/
 * 
 **********************************************************************/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Assisticant.Fields;

namespace Assisticant
{
	/// <summary>
    /// A sentry that controls a computed field.
	/// <seealso cref="UpdateProcedure"/>
	/// <seealso cref="RecycleBin{T}"/>
	/// </summary>
	/// <threadsafety static="true" instance="true"/>
	/// <remarks>
	/// <para>
    /// A computed field is one whose value is determined by an update
	/// procedure. Use a Computed sentry to control such a field.
	/// </para><para>
    /// Define a field of type Computed in the same class as the computed
	/// field, and initialize it with an update procedure, also defined
	/// within the class.
	/// </para><para>
    /// Calculate and set the computed field within
    /// the update procedure. No other code should modify the computed
	/// field.
	/// </para><para>
    /// Before each line of code that gets the computed field, call
	/// the sentry's <see cref="Computed.OnGet"/>. This will ensure
	/// that the field is up-to-date, and will record any dependencies
	/// upon the field.
	/// </para><para>
    /// If the computed field is a collection, consider using a
	/// <see cref="RecycleBin{T}"/> to prevent complete destruction and
	/// recreation of the contents of the collection.
	/// </para>
	/// </remarks>
    /// <example>A class with a computed field.
	/// <code language="C#">
	/// 	public class MyCalculatedObject
	/// 	{
	/// 		private MyDynamicObject _someOtherObject;
	/// 		private string _text;
	/// 		private Computed _depText;
	/// 
	/// 		public MyCalculatedObject( MyDynamicObject someOtherObject )
	/// 		{
	/// 			_someOtherObject = someOtherObject;
	/// 			_depText = new Computed( UpdateText );
	/// 		}
	/// 
	/// 		private void UpdateText()
	/// 		{
	/// 			_text = _someOtherObject.StringProperty;
	/// 		}
	/// 
	/// 		public string Text
	/// 		{
	/// 			get
	/// 			{
	/// 				_depText.OnGet();
	/// 				return _text;
	/// 			}
	/// 		}
	/// 	}
	/// </code>
    /// <code language="VB">
	/// Public Class MyCalculatedObject
	///     Private _someOtherObject As MyDynamicObject
	///     Private _text As String
	///     Private _depText As Computed

	///     Public Sub New(ByVal someOtherObject As MyDynamicObject)
	///         _someOtherObject = someOtherObject
	///         _depText = New Computed(New UpdateProcedure(UpdateText))
	///     End Sub

	///     Private Sub UpdateText()
	///         _text = _someOtherObject.StringProperty
	///     End Sub

	///     Public ReadOnly Property Text() As String
	///         Get
	///             _depText.OnGet()
	///             Return _text
	///         End Get
	///     End Property
	/// End Class
	/// </code>
	/// </example>
	public partial class Computed : Precedent
	{
		public static Computed New(Action update) { return DebugMode ? new NamedComputed(update) : new Computed(update); }
		public static Computed<T> New<T>(Func<T> update) { return new Computed<T>(update); }
		public static NamedComputed New(string name, Action update) { return new NamedComputed(name, update); }
		public static Computed<T> New<T>(string name, Func<T> update) { return new Computed<T>(name, update); }

        private static ThreadLocal<Computed> _currentUpdate = new ThreadLocal<Computed>();

        internal static Computed GetCurrentUpdate()
        {
            return _currentUpdate.Value;
        }

        /// <summary>
        /// Event fired when the computed becomes out-of-date.
        /// <remarks>
        /// This event should not call <see cref="OnGet"/>. However, it should
        /// set up the conditions for OnGet to be called. For example, it could
        /// invalidate a region of the window so that a Paint method later calls
        /// OnGet, or it could signal a thread that will call OnGet.
        /// </remarks>
        /// </summary>
        public event Action Invalidated;

		protected internal Action _update;

		/// <summary>Gets the update method.</summary>
		/// <remarks>This property is used by GuiUpdateHelper.</remarks>
		[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
		public Action UpdateMethod
		{
			get { return _update; }
		}

		private enum StatusType
		{
			OUT_OF_DATE,
			UP_TO_DATE,
			UPDATING,
			UPDATING_AND_OUT_OF_DATE,
            DISPOSED
		};
		private StatusType _status;
        private class PrecedentNode
        {
            public Precedent Precedent;
            public PrecedentNode Next;
        }
		private PrecedentNode _firstPrecedent = null;

		// While updating, the thread that is running the update, and the
		// computeds on other threads that have read the prior value.
		private int _updatingThreadId;
		private List<Computed> _concurrentReaders;

		// True if something other than a computed has read the prior value
		// on another thread. A subscription does this.
		private bool _hasOtherConcurrentReader;

		/// <summary>
        /// Creates a new computed sentry with a given update procedure.
		/// <seealso cref="UpdateProcedure"/>
		/// </summary>
		/// <param name="update">The procedure that updates the value of the controled field.</param>
		/// <remarks>
		/// The update parameter is allowed to be null, so that derived classes
		/// can initialize properly. Due to a limitation of C#, an Update method 
		/// defined in a derived class can't be passed to the constructor of the 
		/// base class. Instead, update must be null and the _update member must 
		/// be set afterward.
		/// </remarks>
		public Computed( Action update )
		{
			_update = update;
			_status = StatusType.OUT_OF_DATE;
		}

		/// <summary>
		/// Call this method before reading the value of a controlled field.
		/// </summary>
		/// <remarks>
		/// If the controlled field is out-of-date, this function calls the
        /// update procedure to bring it back up-to-date. If another computed
        /// is currently updating, that computed depends upon this one; when this
        /// computed goes out-of-date again, that one does as well.
		/// </remarks>
		public void OnGet()
		{
			// Ensure that the attribute is up-to-date.
			bool wasUpdating;
			if (MakeUpToDate(true, out wasUpdating))
			{
				// Establish dependency between the current update
				// and this attribute.
				RecordDependent();

				// If another thread made this attribute out-of-date before the
				// dependency was established, the current update was not told.
				Computed reader = _currentUpdate.Value;
				if (reader != null && !wasUpdating && IsInvalidated())
					reader.MakeOutOfDate();
			}
			else
			{
				// We're still not up-to-date (because of a concurrent change).
				// The current update should similarly not be up-to-date.
                Computed currentUpdate = _currentUpdate.Value;
				if (currentUpdate != null)
					currentUpdate.MakeOutOfDate();
			}
		}

		/// <summary>
		/// Call this method to tear down dependencies prior to destroying
        /// the computed.
		/// </summary>
		/// <remarks>
		/// While it is not absolutely necessary to call this method, doing
		/// so can help the garbage collector to reclaim the object. While
        /// the computed is up-to-date, all of its precedents maintain
		/// pointers. Calling this method destroys those pointers so that
        /// the computed can be removed from memory.
		/// </remarks>
		public void Dispose()
		{
			MakeOutOfDate();
            _status = StatusType.DISPOSED;
		}

        /// <summary>
        /// Read only property that is true when the computed is up-to-date.
        /// </summary>
        public bool IsUpToDate
        {
			get
			{
				lock (this)
				{
					bool isUpToDate = _status == StatusType.UP_TO_DATE;
					return isUpToDate;
				}
			}
        }

        /// <summary>
        /// Read only property that is true when the computed is not updating.
        /// </summary>
        public bool IsNotUpdating
        {
            get
            {
                lock (this)
                {
                    return
                        _status != StatusType.UPDATING &&
                        _status != StatusType.UPDATING_AND_OUT_OF_DATE;
                }
            }
        }

        /// <summary>
        /// Bring the computed up-to-date, but don't take a dependency on it. This is
        /// useful for pre-loading properties of an object as it is created. It avoids
        /// the appearance of a list populated with empty objects while properties
        /// of that object are loaded.
        /// </summary>
        public void Touch()
        {
            bool wasUpdating;
            MakeUpToDate(false, out wasUpdating);
        }

        private bool IsInvalidated()
        {
            lock (this)
            {
                return
                    _status != StatusType.UP_TO_DATE &&
                    _status != StatusType.DISPOSED;
            }
        }

		internal void MakeOutOfDate()
		{
            bool wasUpToDate = false;
			lock ( this )
			{
				if ( _status == StatusType.UP_TO_DATE ||
					_status == StatusType.UPDATING )
				{
                    wasUpToDate = true;

                    // Tell all precedents to forget about me.
                    for (PrecedentNode current = _firstPrecedent; current != null; current = current.Next)
                        current.Precedent.RemoveDependent(this);

                    _firstPrecedent = null;

					if ( _status == StatusType.UP_TO_DATE )
						_status = StatusType.OUT_OF_DATE;
					else if ( _status == StatusType.UPDATING )
						_status = StatusType.UPDATING_AND_OUT_OF_DATE;

                    if (Invalidated != null)
                        Invalidated();
				}
			}

            if (wasUpToDate)
                // Make all indirect dependents out-of-date, too.
                MakeDependentsOutOfDate();
        }

		private bool MakeUpToDate(bool isRead, out bool wasUpdating)
		{
			StatusType formerStatus;
			bool isUpToDate = true;
			List<Computed> concurrentReaders = null;
			bool hasOtherConcurrentReader = false;

			lock ( this )
			{
				// Get the former status.
				formerStatus = _status;
				wasUpdating =
					formerStatus == StatusType.UPDATING ||
					formerStatus == StatusType.UPDATING_AND_OUT_OF_DATE;

				// Reserve the right to update.
				if ( _status == StatusType.OUT_OF_DATE )
				{
					_status = StatusType.UPDATING;
					_updatingThreadId = Environment.CurrentManagedThreadId;
				}
				else if (isRead && wasUpdating &&
					_updatingThreadId != Environment.CurrentManagedThreadId)
				{
					// The reader is about to get the prior value. Remember to tell
					// it when this update finishes. A reader on the same thread is
					// part of a cycle, which would never settle.
					Computed reader = _currentUpdate.Value;
					if (reader == null)
					{
						_hasOtherConcurrentReader = true;
					}
					else
					{
						if (_concurrentReaders == null)
							_concurrentReaders = new List<Computed>();
						_concurrentReaders.Add(reader);
					}
				}
			}

			if (wasUpdating)
			{
				// Report cycles.
				ReportCycles();
				//MLP: Don't throw, because this will mask any exception in an update which caused reentrance.
				//throw new InvalidOperationException( "Cycle discovered during update." );
			}
			else if (formerStatus == StatusType.OUT_OF_DATE)
			{
				// Push myself to the update stack.
				Computed stack = _currentUpdate.Value;
                _currentUpdate.Value = this;

				// Update the attribute.
				try
				{
					_update();
				}
				finally
				{
					// Pop myself off the update stack.
					Computed that = _currentUpdate.Value;
					Debug.Assert(that == this);
                    _currentUpdate.Value = stack;

					lock (this)
					{
						concurrentReaders = _concurrentReaders;
						_concurrentReaders = null;
						hasOtherConcurrentReader = _hasOtherConcurrentReader;
						_hasOtherConcurrentReader = false;

						// Look for changes since the update began.
						if (_status == StatusType.UPDATING)
						{
							_status = StatusType.UP_TO_DATE;
						}
						else if (_status == StatusType.UPDATING_AND_OUT_OF_DATE)
						{
							_status = StatusType.OUT_OF_DATE;
							isUpToDate = false;
						}
						else
							Debug.Assert(false, "Unexpected state in MakeUpToDate");
					}

					if (concurrentReaders != null)
					{
						foreach (Computed concurrentReader in concurrentReaders)
							concurrentReader.MakeOutOfDate();
					}

					// Subscribers are not dependents. Schedule them to read again.
					Action invalidated = Invalidated;
					if (hasOtherConcurrentReader && invalidated != null)
						invalidated();

					// This thread is no longer updating any computed, so it is
					// safe to run the updates that were deferred.
					if (stack == null)
						UpdateScheduler.ResumeDeferredUpdates();
				}
			}

			return isUpToDate;
		}

		internal bool AddPrecedent( Precedent precedent )
		{
			lock ( this )
			{
				if ( _status == StatusType.UPDATING )
				{
                    _firstPrecedent = new PrecedentNode { Precedent = precedent, Next = _firstPrecedent };
                    return true;
				}
				else if ( _status != StatusType.UPDATING_AND_OUT_OF_DATE )
					Debug.Assert( false, "Unexpected state in AddPrecedent" );
                return false;
			}
		}

        static partial void ReportCycles();

		#region Debugger Visualization

		/// <summary>Intended for the debugger. Returns a tree of Computeds that 
		/// use this Computed.</summary>
		/// <remarks>UsedBy is defined separately in Observable and Computed so 
		/// that the user doesn't have to drill down to the final base class, 
		/// Precedent, in order to view this property.</remarks>
		protected DependentVisualizer UsedBy
		{
			get { return new DependentVisualizer(this); }
		}

		/// <summary>Intended for the debugger. Returns a tree of Precedents that 
		/// were accessed when this Computed was last updated.</summary>
		protected PrecedentVisualizer Uses
		{
			get { return new PrecedentVisualizer(this); }
		}

		/// <summary>Intended for the debugger. Returns a tree of Precedents that 
		/// were accessed when this Computed was last updated, collapsed so that
		/// all precedents that have the same name are shown as a single item.</summary>
		protected PrecedentSummarizer UsesSummary
		{
			get { return new PrecedentSummarizer(this); }
		}

		/// <summary>Helper class, intended to be viewed in the debugger, that 
		/// shows a list of Computeds and Observables that are used by this 
		/// Computed.</summary>
		protected class PrecedentVisualizer
		{
			Computed _self;
			public PrecedentVisualizer(Computed self) { _self = self; }
			public override string ToString() { return _self.VisualizerName(true); }

			[DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
			public object[] Items
			{
				get {
					var list = new List<object>();
					lock (_self)
					{
						for (PrecedentNode current = _self._firstPrecedent; current != null; current = current.Next)
						{
							var dep = current.Precedent as Computed;
							var ind = current.Precedent as Observable;
							if (dep != null)
								list.Add(new PrecedentVisualizer(dep));
							else
								list.Add(new LeafVisualizer(ind));
						}
						
						list.Sort((a, b) => a.ToString().CompareTo(b.ToString()));

						// Return as array so that the debugger doesn't offer a useless "Raw View"
						return list.ToArray();
					}
				}
			}
		}
		/// <summary>Helper class, used by <see cref="PrecedentVisualizer"/>, whose 
		/// ToString() method shows [I] plus the "extended name" of an Observable.</summary>
		private class LeafVisualizer
		{
			Observable _self;
			public LeafVisualizer(Observable self) { _self = self; }
			public override string ToString() { return _self.VisualizerName(true); }
		}

		/// <summary>Helper class, intended to be viewed in the debugger, that is 
		/// similar to PrecedentVisualizer except that it collapses all precedents 
		/// with the same name into a single entry.</summary>
		protected class PrecedentSummarizer
		{
			List<Precedent> _precedentsAtThisLevel;
			public PrecedentSummarizer(Precedent self)
			{
				_precedentsAtThisLevel = new List<Precedent>();
				_precedentsAtThisLevel.Add(self);
			}

			public override string ToString()
			{
				var list = _precedentsAtThisLevel;
				if (list.Count > 1)
					return string.Format("x{0} {1}", list.Count, list[0].VisualizerName(false));
				else if (list.Count == 1)
					return list[0].VisualizerName(true);
				else
					return "x0"; // should never happen
			}

			[DebuggerBrowsable(DebuggerBrowsableState.RootHidden)]
			public PrecedentSummarizer[] Items
			{
				get
				{
					var dict = new Dictionary<string, PrecedentSummarizer>();
					foreach (var item in _precedentsAtThisLevel)
					{
						if (item is Computed) lock (item)
						{
							//if (_isComputedTree)
							//{
							//    for (ComputedNode current = item._firstComputed; current != null; current = current.Next)
							//    {
							//        var dep = current.Computed.Target as Computed;
							//        if (dep != null)
							//        {
							//            PrecedentSummarizer child;
							//            if (dict.TryGetValue(dep.ToString(), out child))
							//                child._list.Add(dep);
							//            else
							//                dict[dep.ToString()] = new PrecedentSummarizer(dep, _isComputedTree);
							//        }
							//    }
							//}
							for (PrecedentNode current = (item as Computed)._firstPrecedent; current != null; current = current.Next)
							{
								Precedent p = current.Precedent;
								string name = p.VisualizerName(false);
								PrecedentSummarizer child;
								if (dict.TryGetValue(name, out child))
									child._precedentsAtThisLevel.Add(current.Precedent);
								else
									dict[name] = new PrecedentSummarizer(p);
							}
						}
					}

					return dict.Values.ToArray();
				}
			}
		}

		#endregion
	}
}
