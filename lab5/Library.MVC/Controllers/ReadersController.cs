using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Library.Infrastructure;
using Library.Infrastructure.Models;

namespace Library.MVC.Controllers
{
    public class ReadersController : Controller
    {
        private readonly LibraryContext _context;

        public ReadersController(LibraryContext context)
        {
            _context = context;
        }

        // GET: Readers
        public async Task<IActionResult> Index()
        {
            return View(await _context.Readers.OrderBy(item => item.Id).ToListAsync());
        }

        // GET: Readers/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var readerModel = await _context.Readers
                .FirstOrDefaultAsync(m => m.Id == id);
            if (readerModel == null)
            {
                return NotFound();
            }

            return View(readerModel);
        }

        // GET: Readers/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Readers/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("FullName,Email,BorrowedBooksCount")] ReaderModel readerModel)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(readerModel);
                    await _context.SaveChangesAsync();
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateException exception)
                {
                    ModelState.AddModelError(string.Empty,
                        "База відхилила запис: " + (exception.InnerException?.Message ?? exception.Message));
                }
            }
            return View(readerModel);
        }

        // GET: Readers/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var readerModel = await _context.Readers.FindAsync(id);
            if (readerModel == null)
            {
                return NotFound();
            }
            return View(readerModel);
        }

        // POST: Readers/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,FullName,Email,BorrowedBooksCount")] ReaderModel readerModel)
        {
            if (id != readerModel.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(readerModel);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ReaderModelExists(readerModel.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                catch (DbUpdateException exception)
                {
                    ModelState.AddModelError(string.Empty,
                        "База відхилила оновлення: " + (exception.InnerException?.Message ?? exception.Message));
                }
                if (ModelState.IsValid)
                {
                    return RedirectToAction(nameof(Index));
                }
            }
            return View(readerModel);
        }

        // GET: Readers/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var readerModel = await _context.Readers
                .FirstOrDefaultAsync(m => m.Id == id);
            if (readerModel == null)
            {
                return NotFound();
            }

            return View(readerModel);
        }

        // POST: Readers/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var readerModel = await _context.Readers.FindAsync(id);
            if (readerModel != null)
            {
                _context.Readers.Remove(readerModel);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool ReaderModelExists(int id)
        {
            return _context.Readers.Any(e => e.Id == id);
        }
    }
}
