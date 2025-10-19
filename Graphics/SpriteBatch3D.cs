using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Vector2 = Microsoft.Xna.Framework.Vector2;
using Vector3 = Microsoft.Xna.Framework.Vector3;

namespace TanksRebirth.Graphics;

public class SpriteBatch3D
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly SpriteBatcher3D _batcher;
    private readonly SpriteEffect _defaultEffect;
    // private bool _beginCalled = false;
    private SpriteBatch3DDrawState? _drawState;
    private Dictionary<SpriteFont, IDictionary<char, SpriteFont.Glyph>?> _glyphDictCache = new();

    private bool BeginCalled => _drawState is not null;

    public SpriteBatch3D(GraphicsDevice graphicsDevice)
    {
        this._graphicsDevice = graphicsDevice;
        this._batcher = new SpriteBatcher3D(this._graphicsDevice);
        this._defaultEffect = new SpriteEffect(this._graphicsDevice);
    }

    public void Begin(SpriteSortMode sortMode = SpriteSortMode.Deferred, BlendState? blendState = null,
        SamplerState? samplerState = null, DepthStencilState? depthStencilState = null,
        RasterizerState? rasterizerState = null, Effect? effect = null)
    {
        if (sortMode == SpriteSortMode.Immediate)
        {
            throw new NotImplementedException($"{nameof(SpriteSortMode.Immediate)} is not implemented");
        }
        
        if (BeginCalled)
        {
            throw new InvalidOperationException("Begin cannot be called again until End has been successfully called.");
        }
        
        _drawState = new SpriteBatch3DDrawState(sortMode,
            blendState ?? BlendState.AlphaBlend,
            samplerState ?? SamplerState.LinearClamp,
            // NOTE: we differ from SpriteBatch's default depth buffer state (DepthStencilState.None), because we're
            // assuming a 3D context, where you're more likely to want DepthStencilState.Default
            depthStencilState ?? DepthStencilState.Default,
            rasterizerState ?? RasterizerState.CullCounterClockwise,
            effect ?? this._defaultEffect);
    }
    
    // public void Draw(Texture2D texture, Vector2 position, Rectangle? sourceRectangle, Color color, float rotation,
    //     Vector2 origin, Vector2 scale, SpriteEffects effects, float layerDepth)
    // {
    //     
    // }
    
    private SpriteBatch3DDrawState Draw_GetDrawState() => 
        this._drawState is null
            ? throw new InvalidOperationException(
                "Draw was called, but Begin has not yet been called. Begin must be called successfully before you can call Draw.")
            : _drawState.Value;

    private float GetSortKey(SpriteSortMode sortMode, Texture2D texture)
    {
        if (sortMode != SpriteSortMode.Deferred)
        {
            // See: https://github.com/MonoGame/MonoGame/blob/0ec05e8033000681e95bec784f126cd982a4b9da/MonoGame.Framework/Graphics/SpriteBatch.cs#L195
            // Not trivial to properly implement most sort modes, because:
            // 1. Texture sort uses a MonoGame internal method which we do not have access to and I didn't feel like
            // figuring out a workaround
            // 2. FrontToBack and BackToFront both use the layerDepth parameter which we got rid of (because the
            // z-coordinate should do layering for us)
            // 3. Immediate mode is lame and kind of defeats the whole purpose of why I needed this class in the first
            // place. Didn't feel like bothering to copy that stuff in (not to stop anyone in the future from doing so)
            throw new NotImplementedException($"Sort mode not implemented: {Enum.GetName(sortMode)}");
        }

        return 0;
    }
    
    public void Draw(Texture2D texture, Rectangle? sourceRectangle, Color color, /*Vector2 origin,*/ Matrix transformMatrix, SpriteEffects effects)
    {
        var drawState = this.Draw_GetDrawState();
        var item = _batcher.CreateBatchItem();
        item.Texture = texture;
        item.SortKey = this.GetSortKey(drawState.sortMode, texture);
        
        Vector2 texCoordTL, texCoordBR;
        float w, h;
        if (sourceRectangle is { } srcRect)
        {
            w = srcRect.Width;
            h = srcRect.Height;
            texCoordTL.X = (float)srcRect.X / texture.Width;
            texCoordTL.Y = (float)srcRect.Y / texture.Height;
            texCoordBR.X = (float)(srcRect.X + srcRect.Width) / texture.Width;
            texCoordBR.Y = (float)(srcRect.Y + srcRect.Height) / texture.Height;
        }
        else
        {
            w = texture.Width;
            h = texture.Height;
            texCoordTL = Vector2.Zero;
            texCoordBR = Vector2.One;
        }

        if (effects.HasFlag(SpriteEffects.FlipVertically))
        {
            // NOTE: no allocations here; turns out the C# compiler is smart enough to optimize this!
            // https://sharplab.io/#v2:EYLgHgbALAPgAgJgIwFgBQcDMACR2DC2A3utmdgA4BOAlgG4CGALgKa5TYDKA7gxQGoMANgFcWAZwA8AFQB8ACiosAZtmnZGolkgA02JavWaxCAJSlyJNORvZ5x7XodnsAXjvOnwsUlMBuCzIAX3QgoA
            (texCoordTL.Y, texCoordBR.Y) = (texCoordBR.Y, texCoordTL.Y);
        }
        
        if (effects.HasFlag(SpriteEffects.FlipHorizontally))
        {
            (texCoordTL.X, texCoordBR.X) = (texCoordBR.X, texCoordTL.X);
        }
        
        item.VertexTL.Position = Vector3.Transform(new Vector3(0, 0, 0), transformMatrix);
        item.VertexTL.Color = color;
        item.VertexTL.TextureCoordinate = texCoordTL;
        
        item.VertexTR.Position = Vector3.Transform(new Vector3(w, 0, 0), transformMatrix);
        item.VertexTR.Color = color;
        item.VertexTR.TextureCoordinate = new Vector2(texCoordBR.X, texCoordTL.Y);
        
        item.VertexBL.Position = Vector3.Transform(new Vector3(0, h, 0), transformMatrix);
        item.VertexBL.Color = color;
        item.VertexBL.TextureCoordinate = new Vector2(texCoordTL.X, texCoordBR.Y);
        
        item.VertexBR.Position = Vector3.Transform(new Vector3(w, h, 0), transformMatrix);
        item.VertexBR.Color = color;
        item.VertexBR.TextureCoordinate = texCoordBR;

        if (item.VertexTL.Color.A < 255)
        {
            DoNothing();
        }
        
        FlushIfNeeded(drawState);
    }
    
    public void DoNothing() {}
    
    private void FlushIfNeeded(SpriteBatch3DDrawState drawState)
    {
        if (drawState.sortMode == SpriteSortMode.Immediate)
        {
            _batcher.DrawBatch(drawState.sortMode, drawState.effect);
        }
    }
    
    public void End()
    {
        if (_drawState is null)
        {
            throw new InvalidOperationException("Begin must be called before calling End.");
        }
        
        var drawState = _drawState.Value;
        
        if (drawState.sortMode != SpriteSortMode.Immediate)
        {
            Setup(drawState);
        }
        
        _batcher.DrawBatch(drawState.sortMode, drawState.effect);
        
        _drawState = null;
    }

    private void Setup(SpriteBatch3DDrawState drawState)
    {
        _graphicsDevice.BlendState = drawState.blendState;
        _graphicsDevice.DepthStencilState = drawState.depthStencilState;
        _graphicsDevice.RasterizerState = drawState.rasterizerState;
        _graphicsDevice.SamplerStates[0] = drawState.samplerState;
    }
    
    private struct SpriteBatch3DDrawState
    {
        public SpriteSortMode sortMode;
        public BlendState blendState;
        public SamplerState samplerState;
        public DepthStencilState depthStencilState;
        public RasterizerState rasterizerState;
        public Effect effect;
        
        public SpriteBatch3DDrawState(SpriteSortMode sortMode, BlendState blendState, SamplerState samplerState, DepthStencilState depthStencilState, RasterizerState rasterizerState, Effect effect)
        {
            this.sortMode = sortMode;
            this.blendState = blendState;
            this.samplerState = samplerState;
            this.depthStencilState = depthStencilState;
            this.rasterizerState = rasterizerState;
            this.effect = effect;
        }
    }
    
    private class SpriteBatch3DItem : IComparable<SpriteBatch3DItem>
    {
        public Texture2D? Texture;
        public float SortKey = 0;

        public VertexPositionColorTexture VertexTL;
        public VertexPositionColorTexture VertexTR;
        public VertexPositionColorTexture VertexBL;
        public VertexPositionColorTexture VertexBR;

        public void Set ( float x, float y, float dx, float dy, float w, float h, float sin, float cos, Color color, Vector2 texCoordTL, Vector2 texCoordBR, float depth )
        {
            // TODO, Should we be just assigning the Depth Value to Z?
            // According to http://blogs.msdn.com/b/shawnhar/archive/2011/01/12/spritebatch-billboards-in-a-3d-world.aspx
            // We do.
            VertexTL.Position.X = x+dx*cos-dy*sin;
            VertexTL.Position.Y = y+dx*sin+dy*cos;
            VertexTL.Position.Z = depth;
            VertexTL.Color = color;
            VertexTL.TextureCoordinate.X = texCoordTL.X;
            VertexTL.TextureCoordinate.Y = texCoordTL.Y;

            VertexTR.Position.X = x+(dx+w)*cos-dy*sin;
            VertexTR.Position.Y = y+(dx+w)*sin+dy*cos;
            VertexTR.Position.Z = depth;
            VertexTR.Color = color;
            VertexTR.TextureCoordinate.X = texCoordBR.X;
            VertexTR.TextureCoordinate.Y = texCoordTL.Y;

            VertexBL.Position.X = x+dx*cos-(dy+h)*sin;
            VertexBL.Position.Y = y+dx*sin+(dy+h)*cos;
            VertexBL.Position.Z = depth;
            VertexBL.Color = color;
            VertexBL.TextureCoordinate.X = texCoordTL.X;
            VertexBL.TextureCoordinate.Y = texCoordBR.Y;

            VertexBR.Position.X = x+(dx+w)*cos-(dy+h)*sin;
            VertexBR.Position.Y = y+(dx+w)*sin+(dy+h)*cos;
            VertexBR.Position.Z = depth;
            VertexBR.Color = color;
            VertexBR.TextureCoordinate.X = texCoordBR.X;
            VertexBR.TextureCoordinate.Y = texCoordBR.Y;
        }
        
        public void Set(float x, float y, float w, float h, Color color, Vector2 texCoordTL, Vector2 texCoordBR, float depth)
        {
            VertexTL.Position.X = x;
            VertexTL.Position.Y = y;
            VertexTL.Position.Z = depth;
            VertexTL.Color = color;
            VertexTL.TextureCoordinate.X = texCoordTL.X;
            VertexTL.TextureCoordinate.Y = texCoordTL.Y;

            VertexTR.Position.X = x + w;
            VertexTR.Position.Y = y;
            VertexTR.Position.Z = depth;
            VertexTR.Color = color;
            VertexTR.TextureCoordinate.X = texCoordBR.X;
            VertexTR.TextureCoordinate.Y = texCoordTL.Y;

            VertexBL.Position.X = x;
            VertexBL.Position.Y = y + h;
            VertexBL.Position.Z = depth;
            VertexBL.Color = color;
            VertexBL.TextureCoordinate.X = texCoordTL.X;
            VertexBL.TextureCoordinate.Y = texCoordBR.Y;

            VertexBR.Position.X = x + w;
            VertexBR.Position.Y = y + h;
            VertexBR.Position.Z = depth;
            VertexBR.Color = color;
            VertexBR.TextureCoordinate.X = texCoordBR.X;
            VertexBR.TextureCoordinate.Y = texCoordBR.Y;
        }
        
        public int CompareTo(SpriteBatch3DItem? other)
        {
            if (ReferenceEquals(this, other))
            {
                return 0;
            }
            
            if (other is null)
            {
                return 1;
            }
            
            return SortKey.CompareTo(other.SortKey);
        }
    }
    
    /// <summary>
    /// This class handles the queueing of batch items into the GPU by creating the triangle tesselations
    /// that are used to draw the sprite textures. This class supports int.MaxValue number of sprites to be
    /// batched and will process them into short.MaxValue groups (strided by 6 for the number of vertices
    /// sent to the GPU).
    /// </summary>
    /// <remarks>
    /// Based on SpriteBatcher from MonoGame source code: https://github.com/MonoGame/MonoGame/blob/0ec05e8033000681e95bec784f126cd982a4b9da/MonoGame.Framework/Graphics/SpriteBatcher.cs
    /// </remarks>
    private class SpriteBatcher3D
    {
        /*
         * Note that this class is fundamental to high performance for SpriteBatch games. Please exercise
         * caution when making changes to this class.
         */

        /// <summary>
        /// Initialization size for the batch item list and queue.
        /// </summary>
        private const int InitialBatchSize = 256;
        /// <summary>
        /// The maximum number of batch items that can be processed per iteration
        /// </summary>
        private const int MaxBatchSize = short.MaxValue / 6; // 6 = 4 vertices unique and 2 shared, per quad
        /// <summary>
        /// Initialization size for the vertex array, in batch units.
        /// </summary>
        private const int InitialVertexArraySize = 256;

        /// <summary>
        /// The list of batch items to process.
        /// </summary>
        private SpriteBatch3DItem[] _batchItemList;
        /// <summary>
        /// Index pointer to the next available SpriteBatch3DItem in _batchItemList.
        /// </summary>
        private int _batchItemCount;
            
        /// <summary>
        /// The target graphics device.
        /// </summary>
        private readonly GraphicsDevice _device;

        /// <summary>
        /// Vertex index array. The values in this array never change.
        /// </summary>
        private short[]? _index;

        private VertexPositionColorTexture[]? _vertexArray;

        public SpriteBatcher3D(GraphicsDevice device, int capacity = 0)
        {
            _device = device;

            if (capacity <= 0)
                capacity = InitialBatchSize;
            else
                capacity = (capacity + 63) & (~63); // ensure chunks of 64.

            _batchItemList = new SpriteBatch3DItem[capacity];
            _batchItemCount = 0;

            for (int i = 0; i < capacity; i++)
                _batchItemList[i] = new SpriteBatch3DItem();

            EnsureArrayCapacity(capacity);
        }

        /// <summary>
        /// Reuse a previously allocated SpriteBatch3DItem from the item pool. 
        /// if there is none available grow the pool and initialize new items.
        /// </summary>
        /// <returns></returns>
        public SpriteBatch3DItem CreateBatchItem()
        {
            if (_batchItemCount >= _batchItemList.Length)
            {
                var oldSize = _batchItemList.Length;
                var newSize = oldSize + oldSize/2; // grow by x1.5
                newSize = (newSize + 63) & (~63); // grow in chunks of 64.
                Array.Resize(ref _batchItemList, newSize);
                for(int i=oldSize; i<newSize; i++)
                    _batchItemList[i]=new SpriteBatch3DItem();

                EnsureArrayCapacity(Math.Min(newSize, MaxBatchSize));
            }
            var item = _batchItemList[_batchItemCount++];
            return item;
        }

        /// <summary>
        /// Resize and recreate the missing indices for the index and vertex position color buffers.
        /// </summary>
        /// <param name="numBatchItems"></param>
        private unsafe void EnsureArrayCapacity(int numBatchItems)
        {
            int neededCapacity = 6 * numBatchItems;
            if (_index != null && neededCapacity <= _index.Length)
            {
                // Short circuit out of here because we have enough capacity.
                return;
            }
            short[] newIndex = new short[6 * numBatchItems];
            int start = 0;
            if (_index != null)
            {
                _index.CopyTo(newIndex, 0);
                start = _index.Length / 6;
            }
            fixed (short* indexFixedPtr = newIndex)
            {
                var indexPtr = indexFixedPtr + (start * 6);
                for (var i = start; i < numBatchItems; i++, indexPtr += 6)
                {
                    /*
                     *  TL    TR
                     *   0----1 0,1,2,3 = index offsets for vertex indices
                     *   |   /| TL,TR,BL,BR are vertex references in SpriteBatch3DItem.
                     *   |  / |
                     *   | /  |
                     *   |/   |
                     *   2----3
                     *  BL    BR
                     */
                    // Triangle 1
                    *(indexPtr + 0) = (short)(i * 4);
                    *(indexPtr + 1) = (short)(i * 4 + 1);
                    *(indexPtr + 2) = (short)(i * 4 + 2);
                    // Triangle 2
                    *(indexPtr + 3) = (short)(i * 4 + 1);
                    *(indexPtr + 4) = (short)(i * 4 + 3);
                    *(indexPtr + 5) = (short)(i * 4 + 2);
                }
            }
            _index = newIndex;

            _vertexArray = new VertexPositionColorTexture[4 * numBatchItems];
        }
                    
        /// <summary>
        /// Sorts the batch items and then groups batch drawing into maximal allowed batch sets that do not
        /// overflow the 16 bit array indices for vertices.
        /// </summary>
        /// <param name="sortMode">The type of depth sorting desired for the rendering.</param>
        /// <param name="effect">The custom effect to apply to the drawn geometry</param>
        public unsafe void DrawBatch(SpriteSortMode sortMode, Effect effect)
        {
            if (effect.IsDisposed)
                throw new ObjectDisposedException("effect");

            // nothing to do
            if (_batchItemCount == 0)
                return;
			    
            // sort the batch items
            switch ( sortMode )
            {
                case SpriteSortMode.Texture :                
                case SpriteSortMode.FrontToBack :
                case SpriteSortMode.BackToFront :
                    Array.Sort(_batchItemList, 0, _batchItemCount);
                    break;
            }

            // Determine how many iterations through the drawing code we need to make
            int batchIndex = 0;
            int batchCount = _batchItemCount;
            
            
            // NOTE: had to comment this out because it accesses a private method
            // unchecked
            // {
            //     _device._graphicsMetrics._spriteCount += batchCount;
            // }

            // Iterate through the batches, doing short.MaxValue sets of vertices only.
            while(batchCount > 0)
            {
                // setup the vertexArray array
                var startIndex = 0;
                var index = 0;
                Texture2D? tex = null;

                int numBatchesToProcess = batchCount;
                if (numBatchesToProcess > MaxBatchSize)
                {
                    numBatchesToProcess = MaxBatchSize;
                }
                // Avoid the array checking overhead by using pointer indexing!
                fixed (VertexPositionColorTexture* vertexArrayFixedPtr = _vertexArray)
                {
                    var vertexArrayPtr = vertexArrayFixedPtr;

                    // Draw the batches
                    for (int i = 0; i < numBatchesToProcess; i++, batchIndex++, index += 4, vertexArrayPtr += 4)
                    {
                        SpriteBatch3DItem item = _batchItemList[batchIndex];
                        // if the texture changed, we need to flush and bind the new texture
                        var shouldFlush = !ReferenceEquals(item.Texture, tex);
                        if (shouldFlush)
                        {
                            FlushVertexArray(startIndex, index, effect, tex);

                            tex = item.Texture;
                            startIndex = index = 0;
                            vertexArrayPtr = vertexArrayFixedPtr;
                            _device.Textures[0] = tex;
                        }

                        // store the SpriteBatch3DItem data in our vertexArray
                        *(vertexArrayPtr+0) = item.VertexTL;
                        *(vertexArrayPtr+1) = item.VertexTR;
                        *(vertexArrayPtr+2) = item.VertexBL;
                        *(vertexArrayPtr+3) = item.VertexBR;

                        // Release the texture.
                        item.Texture = null;
                    }
                }
                // flush the remaining vertexArray data
                FlushVertexArray(startIndex, index, effect, tex);
                // Update our batch count to continue the process of culling down
                // large batches
                batchCount -= numBatchesToProcess;
            }
            // return items to the pool.  
            _batchItemCount = 0;
        }

        /// <summary>
        /// Sends the triangle list to the graphics device. Here is where the actual drawing starts.
        /// </summary>
        /// <param name="start">Start index of vertices to draw. Not used except to compute the count of vertices to draw.</param>
        /// <param name="end">End index of vertices to draw. Not used except to compute the count of vertices to draw.</param>
        /// <param name="effect">The custom effect to apply to the geometry</param>
        /// <param name="texture">The texture to draw.</param>
        private void FlushVertexArray(int start, int end, Effect effect, Texture? texture)
        {
            if (start == end)
                return;

            var vertexCount = end - start;

            // Apply each effect pass and render the geometry
            var passes = effect.CurrentTechnique.Passes;
            foreach (var pass in passes)
            {
                pass.Apply();

                // Whatever happens in pass.Apply, make sure the texture being drawn
                // ends up in Textures[0].
                _device.Textures[0] = texture;

                _device.DrawUserIndexedPrimitives(
                    PrimitiveType.TriangleList,
                    _vertexArray,
                    0,
                    vertexCount,
                    _index,
                    0,
                    (vertexCount / 4) * 2,
                    VertexPositionColorTexture.VertexDeclaration);
            }
        }
    }
}



